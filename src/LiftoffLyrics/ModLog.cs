using System;
using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// One place for every log line the mod writes. Every message gets the same prefix, so a
    /// run can be checked with a single grep.
    /// </summary>
    internal static class ModLog
    {
        public const string Prefix = LiftoffLyrics.Core.LogPrefix.Value;

        private static string WithPrefix(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Prefix;
            }

            return text.StartsWith(Prefix, StringComparison.Ordinal)
                ? text
                : Prefix + text;
        }

        public static void Info(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Info, text);
        }

        public static void Warn(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Warning, text);
        }

        public static void Error(this ManualLogSource log, string text)
        {
            Write(log, LogLevel.Error, text);
        }

        private static void Write(ManualLogSource log, LogLevel level, string text)
        {
            if (log == null)
            {
                return;
            }

            try
            {
                log.Log(level, WithPrefix(text));
            }
            catch (Exception)
            {
                // A log line never stops the game or another part.
            }
        }
    }
}