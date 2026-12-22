using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16 on-demand status card. One key shows a small card with the mod version
    /// and only the new switches that are on. The same key hides it; it also fades after
    /// a few seconds. Hidden by default: nothing is drawn and no card lines are built.
    /// </summary>
    public static class StatusCard
    {
        public const string TitlePrefix = "Liftoff Lyrics ";
        public const string OnHeader = "Switches that are on:";
        public const string NoneLine = "No new switches are on.";
        public const string SpotMemoryLabel = "Spot memory";
        public const string NextLinePreviewLabel = "Next line preview";
        public const string SongLookMemoryLabel = "Song look memory";
        public const string NudgeLabel = "Nudge";
        public const string KeepCentreClearLabel = "Keep middle clear";
        public const double ShowSeconds = 4.0;
        public const double FadeSeconds = 0.5;

        /// <summary>
        /// Build the card lines in a fixed plain order. Only switches that are on are
        /// listed. The version is the only number on the card.
        /// </summary>
        public static string[] BuildLines(string version, bool spotMemory, bool nextLinePreview,
            bool songLookMemory, bool nudge, bool keepCentreClear)
        {
            var lines = new List<string>(8);
            lines.Add(TitlePrefix + CleanVersion(version));
            var on = new List<string>(5);
            if (spotMemory)
            {
                on.Add(SpotMemoryLabel);
            }

            if (nextLinePreview)
            {
                on.Add(NextLinePreviewLabel);
            }

            if (songLookMemory)
            {
                on.Add(SongLookMemoryLabel);
            }

            if (nudge)
            {
                on.Add(NudgeLabel);
            }

            if (keepCentreClear)
            {
                on.Add(KeepCentreClearLabel);
            }

            if (on.Count == 0)
            {
                lines.Add(NoneLine);
                return lines.ToArray();
            }

            lines.Add(OnHeader);
            lines.AddRange(on);
            return lines.ToArray();
        }

        public static string CleanVersion(string version)
        {
            var clean = (version ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return "unknown";
            }

            return clean.Replace('\r', ' ').Replace('\n', ' ');
        }
    }

    /// <summary>
    /// Small pure state for the card clock: hidden by default, toggled by one key, and
    /// closed after a few seconds with a short fade. The hidden path only returns.
    /// </summary>
    public sealed class StatusCardState
    {
        public bool Visible { get; private set; }
        public float Alpha { get; private set; }
        public double From { get; private set; }
        public double Until { get; private set; }

        public StatusCardState()
        {
            Visible = false;
            Alpha = 0f;
            From = 0.0;
            Until = 0.0;
        }

        /// <summary>Return true when the key showed the card, false when it hid it.</summary>
        public bool Toggle(double now)
        {
            if (Visible)
            {
                Hide();
                return false;
            }

            Show(now);
            return true;
        }

        public void Show(double now)
        {
            Visible = true;
            From = now;
            Until = now + StatusCard.ShowSeconds;
            Alpha = 1f;
        }

        public void Hide()
        {
            Visible = false;
            Alpha = 0f;
            From = 0.0;
            Until = 0.0;
        }

        /// <summary>Advance the fade and close the card after its few seconds.</summary>
        public void Tick(double now)
        {
            if (!Visible)
            {
                Alpha = 0f;
                return;
            }

            if (now >= Until)
            {
                Visible = false;
                Alpha = 0f;
                return;
            }

            var left = Until - now;
            if (left <= 0.0)
            {
                Visible = false;
                Alpha = 0f;
                return;
            }

            Alpha = left < StatusCard.FadeSeconds
                ? (float)(left / StatusCard.FadeSeconds)
                : 1f;
        }
    }
}
