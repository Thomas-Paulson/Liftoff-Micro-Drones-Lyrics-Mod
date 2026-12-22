using System;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>World box of the next line preview. One instance is reused, so a steady frame allocates nothing.</summary>
    public sealed class PreviewGeometry
    {
        public Vec3 Centre;
        public Vec3 Right = new Vec3(1, 0, 0);
        public Vec3 Up = new Vec3(0, 1, 0);
        public double Width = 0.4;
        public double Height = 0.2;

        public void CopyFrom(PreviewGeometry other)
        {
            if (other == null)
            {
                return;
            }

            Centre = other.Centre;
            Right = other.Right;
            Up = other.Up;
            Width = other.Width;
            Height = other.Height;
        }
    }

    /// <summary>
    /// The faint next-line preview state. It is only a draw hint: it never counts as a
    /// placement, never enters the box or emphasis list, and only turns on for a short
    /// lead window before the next line starts. Clear on every path that cannot prove the
    /// spot is planned and safe. Off means no work and no draw.
    /// </summary>
    public sealed class NextLinePreview
    {
        public const double LeadSeconds = 1.5;
        public const int MaxWords = 3;
        public const double MaxAlpha = 0.16;

        public bool Active;
        public int LineIndex = -1;
        public string Text = string.Empty;
        public LineSpot Spot;
        public readonly PreviewGeometry Pose = new PreviewGeometry();
        public string Reason = "off";

        public void Clear(string reason)
        {
            Active = false;
            LineIndex = -1;
            Text = string.Empty;
            Spot = null;
            Reason = reason ?? string.Empty;
        }

        public static bool InWindow(double now, double lineStart)
        {
            return now >= lineStart - LeadSeconds && now < lineStart;
        }

        /// <summary>
        /// Check the timing and scene gates for the next line. Returns true only inside the
        /// short lead window, when the feature is on, the scene is ready and the line is not
        /// already showing. Every refusal clears the preview.
        /// </summary>
        public bool UpdateWindow(bool enabled, bool allowed, bool running, bool lineShown,
            double now, int lineIndex, double lineStart)
        {
            if (!enabled)
            {
                Clear("off");
                return false;
            }

            if (!allowed || !running)
            {
                Clear("not shown");
                return false;
            }

            if (lineShown)
            {
                Clear("real line started");
                return false;
            }

            if (lineIndex < 0)
            {
                Clear("no next line");
                return false;
            }

            if (now < lineStart - LeadSeconds)
            {
                Clear("waiting for lead time");
                return false;
            }

            if (now >= lineStart)
            {
                Clear("real line started");
                return false;
            }

            if (Active && LineIndex != lineIndex)
            {
                Clear("line changed");
            }

            Reason = "in lead window";
            return true;
        }

        public void Show(int lineIndex, string text, LineSpot spot, PreviewGeometry pose)
        {
            if (lineIndex < 0 || spot == null || pose == null || string.IsNullOrEmpty(text))
            {
                Clear("no safe spot");
                return;
            }

            Active = true;
            LineIndex = lineIndex;
            Text = text;
            Spot = spot;
            Pose.CopyFrom(pose);
            Reason = "safe planned spot";
        }

        /// <summary>Find the next line whose start is still ahead of the song clock.</summary>
        public static bool FindNextLine(LyricTrack track, int lineIndex, double now,
            out int nextIndex, out double nextStart)
        {
            nextIndex = -1;
            nextStart = 0.0;
            if (track == null || track.Lines == null || track.Lines.Count == 0)
            {
                return false;
            }

            var start = lineIndex < 0 ? 0 : lineIndex;
            for (var i = start; i < track.Lines.Count; i++)
            {
                var line = track.Lines[i];
                if (line.Start > now)
                {
                    nextIndex = i;
                    nextStart = line.Start;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Append the first few words of a line into a caller-owned builder, with no extra list.</summary>
        public static int AppendFirstWords(TimedLine line, int maxWords, StringBuilder scratch)
        {
            if (scratch == null)
            {
                return 0;
            }

            scratch.Clear();
            if (line == null || line.Words == null || maxWords <= 0)
            {
                return 0;
            }

            var count = 0;
            for (var i = 0; i < line.Words.Length && count < maxWords; i++)
            {
                var word = line.Words[i];
                if (string.IsNullOrEmpty(word))
                {
                    continue;
                }

                if (count > 0)
                {
                    scratch.Append(' ');
                }

                scratch.Append(word);
                count++;
            }

            return count;
        }

        /// <summary>True when the preview box touches a live word box. The preview must then stay hidden.</summary>
        public static bool OverlapsLive(ScreenBox preview, ScreenBox live)
        {
            return ScreenBox.Overlaps(preview, live, 0.02);
        }
    }
}
