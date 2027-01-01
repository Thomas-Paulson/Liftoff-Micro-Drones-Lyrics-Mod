using System.Collections.Generic;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The two small windows drawn with Unity's own immediate-mode GUI. This needs no font
    /// asset and no object in the scene, so the panel still shows when the text library
    /// cannot make a word: it is the one thing on screen that always works.
    /// </summary>
    internal static class OnScreenUi
    {
        private static GUIStyle _label;
        private static int _labelSize;
        private static GUIStyle _big;
        private static int _bigSize;
        private static GUIStyle _proof;
        private static int _proofSize;
        private static GUIStyle _selfTest;
        private static int _selfTestSize;

        private static readonly Color FaultColour = new Color(1f, 0.36f, 0.32f, 1f);
        private static readonly Color PassColour = new Color(0.55f, 0.95f, 0.60f, 1f);
        private static readonly Color TextColour = new Color(0.93f, 0.96f, 1f, 1f);
        private static readonly Color HintColour = new Color(0.72f, 0.78f, 0.86f, 1f);

        /// <summary>The corner panel: one small line per item, FAIL lines in red.</summary>
        public static void Panel(List<PanelLine> lines, float alpha)
        {
            if (lines == null || lines.Count == 0 || alpha <= 0.01f)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.4f;
            var width = Mathf.Min(Screen.width * 0.46f, 660f);
            var height = pad * 2f + lineHeight * lines.Count;
            var rect = new Rect(12f, 12f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.62f * alpha);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            for (var i = 0; i < lines.Count; i++)
            {
                style.normal.textColor = Fade(lines[i].IsFault ? FaultColour : TextColour, alpha);
                LabelFit(style, new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), lines[i].Text,
                    _labelSize);
                y += lineHeight;
            }
        }

        /// <summary>
        /// 1.161.16 on-demand status card: a small box in the bottom-right corner with
        /// the mod version and only the switches that are on. It is drawn only while the
        /// card is visible; hidden means this method is never called.
        /// </summary>
        public static void StatusCard(string[] lines, float alpha)
        {
            if (lines == null || lines.Length == 0 || alpha <= 0.01f)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.4f;
            var width = Mathf.Min(Screen.width * 0.42f, 420f);
            var height = pad * 2f + lineHeight * lines.Length;
            var rect = new Rect(Screen.width - width - 12f, Screen.height - height - 12f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.68f * alpha);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            for (var i = 0; i < lines.Length; i++)
            {
                style.fontStyle = i == 0 ? FontStyle.Bold : FontStyle.Normal;
                var colour = i == 0 ? TextColour : (i == 1 ? HintColour : PassColour);
                style.normal.textColor = Fade(colour, alpha);
                LabelFit(style, new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                    lines[i] ?? string.Empty, _labelSize);
                y += lineHeight;
            }

            style.fontStyle = FontStyle.Normal;
        }

        /// <summary>
        /// The F9 placement debug overlay: one small box in the top-right corner with the
        /// nearest word's spot score, runner-up score, clear share and height.
        /// </summary>
        public static void PlacementDebug(string[] lines)
        {
            if (lines == null || lines.Length == 0)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.4f;
            var width = Mathf.Min(Screen.width * 0.40f, 560f);
            var height = pad * 2f + lineHeight * lines.Length;
            var rect = new Rect(Screen.width - width - 12f, 12f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.68f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            for (var i = 0; i < lines.Length; i++)
            {
                style.normal.textColor = i == 0 ? TextColour : HintColour;
                LabelFit(style, new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                    lines[i] ?? string.Empty, _labelSize);
                y += lineHeight;
            }
        }

        /// <summary>
        /// The ghost line: a faint outline and hairline text of the predicted line. It is
        /// only a draw call, so it never counts as a placement; a real word never overlaps it.
        /// </summary>
        public static void GhostLine(string text, Rect rect)
        {
            if (rect.width < 4f || rect.height < 4f)
            {
                return;
            }

            var previous = GUI.color;
            var edge = 2f;
            GUI.color = new Color(0.82f, 0.92f, 1f, 0.30f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, edge), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - edge, rect.width, edge), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, edge, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - edge, rect.y, edge, rect.height), Texture2D.whiteTexture);
            if (!string.IsNullOrEmpty(text))
            {
                var style = Style();
                style.normal.textColor = new Color(0.90f, 0.95f, 1f, 0.38f);
                LabelFit(style, rect, text, _labelSize);
            }

            GUI.color = previous;
        }

        /// <summary>
        /// 1.161.16: the next-line preview: very faint plain text only, with no outline, box,
        /// glow or shadow, so it is never mistaken for a real lyric. The alpha stays well
        /// below the live word alpha and this path never touches emphasis.
        /// </summary>
        public static void NextLineGhost(string text, Rect rect)
        {
            if (rect.width < 4f || rect.height < 4f || string.IsNullOrEmpty(text))
            {
                return;
            }

            var previous = GUI.color;
            var style = Style();
            style.normal.textColor = new Color(0.80f, 0.88f, 1f, (float)NextLinePreview.MaxAlpha);
            LabelFit(style, rect, text, _labelSize);
            GUI.color = previous;
        }

        /// <summary>
        /// One large centred line: the 30 s failsafe reason. It uses the same built-in GUI
        /// font as the panel, so it still shows when the text library or shader is off.
        /// </summary>
        public static void BigLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            var style = BigStyle();
            var height = _bigSize * 2.2f;
            var width = Mathf.Min(Screen.width * 0.92f, _bigSize * 34f);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.18f, width, height);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;
            style.normal.textColor = FaultColour;
            LabelFit(style, rect, line, _bigSize);
        }

        /// <summary>
        /// The F10 placement self-test screen: a centred panel with a large title, one
        /// readable line per case, a clear PASS or FAIL word at the end of each line, the
        /// total at the bottom and the Numpad Enter hint. It only draws an open result.
        /// </summary>
        public static void PlacementSelfTest(PlacementSelfTestResult result, string fileNote)
        {
            if (result == null || result.Cases.Count == 0)
            {
                return;
            }

            var style = SelfTestStyle();
            var pad = _selfTestSize * 0.8f;
            var lineHeight = _selfTestSize * 1.42f;
            var width = Mathf.Min(Screen.width * 0.94f, 1320f);
            var count = result.Cases.Count;
            var ruleCount = result.Rules != null ? result.Rules.Checks.Count : 0;
            var height = pad * 2f + lineHeight * (count + ruleCount + 7f);
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.86f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            style.fontSize = _selfTestSize + 6;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = TextColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight * 1.2f),
                "Liftoff Lyrics - placement self-test (F10)", style);
            y += lineHeight * 1.35f;

            style.fontSize = _selfTestSize;
            style.fontStyle = FontStyle.Normal;
            for (var i = 0; i < count; i++)
            {
                var c = result.Cases[i];
                style.normal.textColor = c.Passed ? PassColour : FaultColour;
                GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), c.Line, style);
                y += lineHeight;
            }

            if (ruleCount > 0)
            {
                y += lineHeight * 0.15f;
                style.fontSize = _selfTestSize;
                style.fontStyle = FontStyle.Bold;
                style.normal.textColor = TextColour;
                GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), "Rules:", style);
                y += lineHeight;
                style.fontStyle = FontStyle.Normal;
                for (var i = 0; i < ruleCount; i++)
                {
                    var rule = result.Rules.Checks[i];
                    style.normal.textColor = rule.State == RuleCheckState.Pass
                        ? PassColour
                        : (rule.State == RuleCheckState.Fail ? FaultColour : HintColour);
                    GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), rule.Line, style);
                    y += lineHeight;
                }
            }

            y += lineHeight * 0.15f;
            style.fontSize = _selfTestSize + 3;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = result.AllPassed ? PassColour : FaultColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight * 1.15f),
                result.Summary, style);
            y += lineHeight * 1.25f;

            style.fontSize = _selfTestSize;
            style.fontStyle = FontStyle.Normal;
            style.normal.textColor = HintColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                "Numpad Enter: copy to logs\\selftest-<time>.txt    F10 or Esc: close", style);
            y += lineHeight;
            if (!string.IsNullOrEmpty(fileNote))
            {
                style.normal.textColor = TextColour;
                GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), fileNote, style);
            }

            style.fontSize = _selfTestSize;
            style.fontStyle = FontStyle.Normal;
        }

        /// <summary>
        /// One small line at the bottom of the view while the proof demo runs:
        /// PROOF drawn/total. It is drawn with Unity's own GUI font.
        /// </summary>
        public static void ProofLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            var style = ProofStyle();
            var height = _proofSize * 2.0f;
            var width = Mathf.Min(Screen.width * 0.4f, _proofSize * 16f);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 24f, width, height);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.62f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;
            style.normal.textColor = TextColour;
            LabelFit(style, rect, line, _proofSize);
        }

        /// <summary>
        /// One small line at the bottom of the view: the short hint or error line. It uses the
        /// same built-in GUI font and style as the proof line, so it shows without a text mesh.
        /// </summary>
        public static void HintLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            var style = ProofStyle();
            var height = _proofSize * 2.0f;
            var width = Mathf.Min(Screen.width * 0.86f, _proofSize * 64f);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 24f, width, height);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.62f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;
            style.normal.textColor = HintColour;
            LabelFit(style, rect, line, _proofSize);
        }

        /// <summary>
        /// Last-resort current lyric line, drawn at the bottom of the view with Unity's own
        /// GUI font. It shows only when neither the wall pieces nor the in-world on-screen
        /// line have the current line, so something always carries the words.
        /// </summary>
        public static void CurrentLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            var style = BigStyle();
            var height = _bigSize * 2.0f;
            var width = Mathf.Min(Screen.width * 0.92f, _bigSize * 34f);
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.10f, width, height);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;
            style.normal.textColor = TextColour;
            LabelFit(style, rect, line, _bigSize);
        }

        /// <summary>Last-resort one-line message when the normal panel itself throws.</summary>
        public static void Fallback(string line)
        {
            GUI.Label(new Rect(12f, 12f, Mathf.Max(200f, Screen.width - 24f), 48f),
                string.IsNullOrEmpty(line) ? "FAIL panel: draw failed" : line);
        }

        /// <summary>The settings menu: a title, a hint line, and one line per setting.</summary>
        public static void Menu(SettingsMenu menu)
        {
            if (menu == null || !menu.Open)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.5f;
            var width = Mathf.Min(Screen.width * 0.56f, 760f);
            var rows = menu.Count;
            var height = pad * 2f + lineHeight * (rows + 3);
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.72f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            style.normal.textColor = TextColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                "Liftoff Lyrics - settings", style);
            y += lineHeight;

            var hintY = rect.y + rect.height - pad - lineHeight * 2f;
            for (var i = 0; i < rows; i++)
            {
                var selected = i == menu.Index;
                if (selected)
                {
                    GUI.backgroundColor = new Color(1f, 0.62f, 0.28f, 0.28f);
                    GUI.Box(new Rect(rect.x + pad * 0.6f, y, rect.width - pad * 1.2f, lineHeight), GUIContent.none);
                    GUI.backgroundColor = previous;
                }

                style.normal.textColor = selected ? Color.white : TextColour;
                GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                    (selected ? "> " : "  ") + menu.NameAt(i) + ":  " + menu.ValueAt(i), style);
                y += lineHeight;
            }

            style.normal.textColor = HintColour;
            GUI.Label(new Rect(rect.x + pad, hintY, rect.width - pad * 2f, lineHeight),
                "Numpad 8 next, Numpad 7 back, Numpad + changes, Numpad 9 or 0 closes and saves", style);
            GUI.Label(new Rect(rect.x + pad, hintY + lineHeight, rect.width - pad * 2f, lineHeight),
                "The style, the word size and the letter effects change the words at once. The rest applies to the next line.",
                style);
        }

        /// <summary>
        /// The song picker. It only reads the picker state: no file scan, no lyric parse and
        /// no mesh build happens here. Rows keep one fixed height and the smooth scroll moves
        /// the list by its fraction.
        /// </summary>
        public static void SongPicker(SongPickerState picker)
        {
            if (picker == null || !picker.Open)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.5f;
            var rowHeight = SongPickerLayout.RowHeight;
            var rows = SongPickerLayout.VisibleRows;
            var width = Mathf.Min(Screen.width * 0.68f, 900f);
            var height = pad * 2f + lineHeight * 5.6f + rowHeight * rows;
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var x = rect.x + pad;
            var y = rect.y + pad;
            style.normal.textColor = TextColour;
            GUI.Label(new Rect(x, y, width - pad * 2f, lineHeight), "Liftoff Lyrics - song picker", style);
            y += lineHeight;

            style.normal.textColor = HintColour;
            GUI.Label(new Rect(x, y, width - pad * 2f, lineHeight),
                SongPickerFormat.SearchLine(picker.Filter, picker.Sort), style);
            y += lineHeight;

            var status = picker.Note.Length > 0
                ? picker.Note
                : (picker.VisibleCount == 0
                    ? SongPickerFormat.EmptyLine(picker.Filter)
                    : SongPickerFormat.CountLine(picker.VisibleCount, picker.Total));
            style.normal.textColor = TextColour;
            GUI.Label(new Rect(x, y, width - pad * 2f, lineHeight), status, style);
            y += lineHeight * 1.2f;

            var listRect = new Rect(rect.x + pad * 0.5f, y, width - pad, rowHeight * rows);
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
            GUI.Box(listRect, GUIContent.none);
            GUI.backgroundColor = previous;

            GUI.BeginGroup(listRect);
            try
            {
                if (picker.VisibleCount == 0)
                {
                    style.normal.textColor = HintColour;
                    var empty = picker.Note.Length > 0
                        ? picker.Note
                        : SongPickerFormat.EmptyLine(picker.Filter);
                    GUI.Label(new Rect(pad, 0f, listRect.width - pad * 2f, rowHeight), empty, style);
                }
                else
                {
                    var first = SongPickerLayout.FirstRow(picker.Scroll);
                    var last = first + rows + 1;
                    for (var i = first; i <= last; i++)
                    {
                        if (i < 0 || i >= picker.VisibleCount)
                        {
                            continue;
                        }

                        var top = SongPickerLayout.RowTop(i, picker.Scroll);
                        if (top + rowHeight < 0f || top > listRect.height)
                        {
                            continue;
                        }

                        var song = picker.SongAt(i);
                        var selected = i == picker.Selected;
                        if (selected)
                        {
                            GUI.backgroundColor = new Color(1f, 0.62f, 0.28f, 0.32f);
                            GUI.Box(new Rect(pad * 0.4f, top, listRect.width - pad * 0.8f, rowHeight - 2f),
                                GUIContent.none);
                            GUI.backgroundColor = previous;
                        }

                        var playing = song != null && picker.IsPlaying(song.Path);
                        var loading = song != null && picker.IsLoading(song.Path);
                        style.normal.textColor = selected
                            ? Color.white
                            : (playing ? new Color(0.55f, 0.95f, 0.6f, 1f) : TextColour);
                        GUI.Label(new Rect(pad, top, listRect.width - pad * 2f, rowHeight),
                            SongPickerFormat.RowLabel(song, selected, playing, loading), style);
                    }
                }
            }
            finally
            {
                GUI.EndGroup();
            }

            var hintY = rect.y + rect.height - pad - lineHeight * 2f;
            style.normal.textColor = HintColour;
            GUI.Label(new Rect(x, hintY, width - pad * 2f, lineHeight),
                "Type to search, Up/Down scrolls, Enter plays, Tab changes sort", style);
            GUI.Label(new Rect(x, hintY + lineHeight, width - pad * 2f, lineHeight),
                "Backspace deletes, Esc closes. The list position is kept for next time.", style);
        }

        public static void SongFinder(SongFinder finder)
        {
            if (finder == null || !finder.Open)
            {
                return;
            }

            var style = Style();
            var pad = _labelSize * 0.7f;
            var lineHeight = _labelSize * 1.5f;
            var width = Mathf.Min(Screen.width * 0.62f, 820f);
            var height = Mathf.Min(Screen.height * 0.78f, pad * 2f + lineHeight * 16f);
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.76f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = previous;

            var y = rect.y + pad;
            style.normal.textColor = TextColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), "Song Finder", style);
            y += lineHeight;

            style.normal.textColor = HintColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight),
                "Search: " + finder.SearchText + (finder.Busy ? "  (working...)" : string.Empty), style);
            y += lineHeight;

            if (finder.Busy)
            {
                var barRect = new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight * 0.5f);
                GUI.backgroundColor = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                GUI.Box(barRect, GUIContent.none);
                GUI.backgroundColor = previous;
                var fill = new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(finder.Progress), barRect.height);
                GUI.backgroundColor = new Color(0.9f, 0.55f, 0.2f, 0.9f);
                GUI.Box(fill, GUIContent.none);
                GUI.backgroundColor = previous;
                y += lineHeight;
            }

            style.normal.textColor = HintColour;
            GUI.Label(new Rect(rect.x + pad, y, rect.width - pad * 2f, lineHeight), finder.Status, style);
            y += lineHeight;

            var listTop = y;
            var listHeight = rect.y + rect.height - pad - lineHeight * 2f - listTop;
            var rowHeight = lineHeight;
            var visibleRows = Mathf.Max(1, Mathf.FloorToInt(listHeight / rowHeight));
            var start = 0;
            if (finder.Selected >= visibleRows)
            {
                start = finder.Selected - visibleRows + 1;
            }

            for (var i = 0; i < visibleRows; i++)
            {
                var index = start + i;
                if (index >= finder.Results.Count)
                {
                    break;
                }

                var item = finder.Results[index];
                var selected = index == finder.Selected;
                if (selected)
                {
                    GUI.backgroundColor = new Color(1f, 0.62f, 0.28f, 0.28f);
                    GUI.Box(new Rect(rect.x + pad * 0.6f, listTop + i * rowHeight, rect.width - pad * 1.2f, rowHeight), GUIContent.none);
                    GUI.backgroundColor = previous;
                }

                style.normal.textColor = selected ? Color.white : TextColour;
                var title = string.IsNullOrEmpty(item.title) ? item.identifier : item.title;
                var creator = string.IsNullOrEmpty(item.creator) ? string.Empty : " - " + item.creator;
                GUI.Label(new Rect(rect.x + pad, listTop + i * rowHeight, rect.width - pad * 2f, rowHeight),
                    (selected ? "> " : "  ") + title + creator, style);
            }

            var hintY = rect.y + rect.height - pad - lineHeight * 2f;
            style.normal.textColor = HintColour;
            GUI.Label(new Rect(rect.x + pad, hintY, rect.width - pad * 2f, lineHeight),
                "Type to search, Enter searches or downloads, Numpad 7/8 move, Backspace or Esc goes back", style);
            GUI.Label(new Rect(rect.x + pad, hintY + lineHeight, rect.width - pad * 2f, lineHeight),
                "Audio and lyric files are saved in the song folder and added to the playlist.", style);
        }

        private static GUIStyle BigStyle()
        {
            var size = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.05f), 28, 64);
            if (_big == null || size != _bigSize)
            {
                _bigSize = size;
                _big = new GUIStyle(GUI.skin.label);
                _big.fontSize = size;
                _big.fontStyle = FontStyle.Bold;
                _big.alignment = TextAnchor.MiddleCenter;
                _big.wordWrap = false;
                _big.clipping = TextClipping.Overflow;
                _big.normal.textColor = FaultColour;
            }

            return _big;
        }

        /// <summary>One small style, created once and reused: no font asset, only the built-in GUI font.</summary>
        private static GUIStyle Style()
        {
            var size = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.017f), 11, 22);
            if (_label == null || size != _labelSize)
            {
                _labelSize = size;
                _label = new GUIStyle(GUI.skin.label);
                _label.fontSize = size;
                _label.alignment = TextAnchor.UpperLeft;
                _label.clipping = TextClipping.Clip;
                _label.normal.textColor = TextColour;
            }

            return _label;
        }

        private static GUIStyle SelfTestStyle()
        {
            var size = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.020f), 14, 24);
            if (_selfTest == null || size != _selfTestSize)
            {
                _selfTestSize = size;
                _selfTest = new GUIStyle(GUI.skin.label);
                _selfTest.fontSize = size;
                _selfTest.alignment = TextAnchor.UpperLeft;
                _selfTest.wordWrap = false;
                _selfTest.clipping = TextClipping.Clip;
                _selfTest.normal.textColor = TextColour;
            }

            return _selfTest;
        }

        private static GUIStyle ProofStyle()
        {
            var size = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.017f), 11, 22);
            if (_proof == null || size != _proofSize)
            {
                _proofSize = size;
                _proof = new GUIStyle(GUI.skin.label);
                _proof.fontSize = size;
                _proof.alignment = TextAnchor.MiddleCenter;
                _proof.clipping = TextClipping.Clip;
                _proof.normal.textColor = TextColour;
            }

            return _proof;
        }

        /// <summary>
        /// 1.161.84: draw one readout line inside its box. A long line first shrinks its
        /// font, then trims with an ellipsis only if it still does not fit at the smallest
        /// size, so a long title, word or cost is never cut by the box edge.
        /// </summary>
        private static void LabelFit(GUIStyle style, Rect rect, string text, int baseSize)
        {
            var body = text ?? string.Empty;
            style.fontSize = baseSize;
            if (body.Length == 0)
            {
                GUI.Label(rect, body, style);
                return;
            }

            var measured = style.CalcSize(new GUIContent(body)).x;
            var size = ReadoutFit.FontSize(baseSize, measured, rect.width, ReadoutFit.MinFontSize);
            style.fontSize = size;
            // 1.161.84: the shrink is a linear estimate. A glyph wider than the average
            // letter (a capital W, an emoji) can leave the line wider than the box at any
            // shrunk size, so measure at the chosen size and trim when it still overflows.
            if (style.CalcSize(new GUIContent(body)).x > rect.width)
            {
                body = FitText(style, body, rect.width);
            }

            GUI.Label(rect, body, style);
            style.fontSize = baseSize;
        }

        private static string FitText(GUIStyle style, string text, float maxWidth)
        {
            const string ellipsis = "...";
            if (style.CalcSize(new GUIContent(ellipsis)).x > maxWidth)
            {
                return string.Empty;
            }

            var low = 0;
            var high = text.Length;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                // 1.161.84: never cut between a high and a low surrogate; keep the pair or drop it.
                if (mid > 0 && mid < text.Length && char.IsHighSurrogate(text[mid - 1]) &&
                    char.IsLowSurrogate(text[mid]))
                {
                    high = mid - 1;
                    continue;
                }

                var candidate = text.Substring(0, mid).TrimEnd() + ellipsis;
                if (style.CalcSize(new GUIContent(candidate)).x <= maxWidth)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return low <= 0 ? ellipsis : text.Substring(0, low).TrimEnd() + ellipsis;
        }

        private static Color Fade(Color colour, float alpha)
        {
            colour.a = Mathf.Clamp01(alpha);
            return colour;
        }
    }
}
