using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.50 check for the corner panel line clip. PanelText.Clip cuts a long detail
    /// at MaxDetail = 110 UTF-16 units with value.Substring(0, most). When an emoji (two
    /// UTF-16 units, one glyph) straddles that cut, the line keeps the high surrogate and
    /// drops the low one, so the panel shows a broken half-glyph before "...". The other
    /// shorteners in the mod (UserMessages.Clean, ControlAppText.OneLine) already back
    /// off one unit to keep a surrogate pair whole; PanelText.Clip did not.
    /// </summary>
    internal static class RoundTwelvePanelClipCheck
    {
        private static bool HasLoneSurrogate(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (char.IsHighSurrogate(c) && !(i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])))
                {
                    return true;
                }

                if (char.IsLowSurrogate(c) && !(i > 0 && char.IsHighSurrogate(value[i - 1])))
                {
                    return true;
                }
            }

            return false;
        }

        public static void Run()
        {
            Program.Section("Panel detail clip keeps an emoji whole (1.161.50)");
            // 109 plain chars then one emoji: the high surrogate is at index 109 and the
            // low surrogate at index 110, so a 110-unit cut lands between the pair.
            var detail = new string('a', 109) + "\U0001F600" + new string('b', 20);
            var facts = new PanelFacts
            {
                Version = "1.161.50",
                Loop = true,
                Shader = detail,
                Fault = detail
            };
            var lines = PanelText.Build(facts, null);
            var shader = string.Empty;
            var fault = string.Empty;
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Text.StartsWith("Shader: ", StringComparison.Ordinal))
                {
                    shader = lines[i].Text.Substring(8);
                }

                if (lines[i].Text.StartsWith("FAIL ", StringComparison.Ordinal))
                {
                    fault = lines[i].Text.Substring(5);
                }
            }

            var ok = shader.Length > 0 && fault.Length > 0 &&
                     !HasLoneSurrogate(shader) && !HasLoneSurrogate(fault) &&
                     shader.EndsWith("...", StringComparison.Ordinal) &&
                     fault.EndsWith("...", StringComparison.Ordinal) &&
                     shader.IndexOf('\uFFFD') < 0 && fault.IndexOf('\uFFFD') < 0;
            Program.Check(ok,
                "a panel detail with an emoji at the 110-unit clip boundary keeps the surrogate pair whole " +
                "(no lone surrogate before \"...\"; shader cut is " + shader.Length +
                " chars, fault cut is " + fault.Length + " chars)");
        }
    }
}
