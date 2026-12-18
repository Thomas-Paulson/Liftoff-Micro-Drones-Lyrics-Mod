using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The order the mod tries to get words on the screen, and the one it ends on when none
    /// works. The neon style builds its own shapes and needs no text library, so a machine
    /// with no usable font still shows the words.
    /// </summary>
    public sealed class TextChain
    {
        public const string TmpSettings = "the game's TMP settings font";
        public const string TmpLoaded = "a TMP font already in memory";
        public const string GameFont = "the game's own font file";
        public const string SystemFont = "a system font";
        public const string Neon = "neon letters";

        public static string[] Routes()
        {
            return new[] { TmpSettings, TmpLoaded, GameFont, SystemFont, Neon };
        }

        private readonly List<string> _tried = new List<string>(5);

        /// <summary>The route that worked, or <see cref="Neon"/> when none did.</summary>
        public string Route { get; private set; } = Neon;

        /// <summary>True when the words come from neon shapes, not from a text library.</summary>
        public bool UsingNeon
        {
            get { return string.Equals(Route, Neon, StringComparison.Ordinal); }
        }

        public List<string> Tried
        {
            get { return _tried; }
        }

        /// <summary>
        /// Try each route in order until one works. <paramref name="attempt"/> gets the route
        /// name and says whether it worked. <paramref name="log"/> gets one line per attempt,
        /// so the log shows exactly where it stopped.
        /// </summary>
        public bool Run(Func<string, bool> attempt, Action<string> log)
        {
            _tried.Clear();
            Route = Neon;

            var routes = Routes();
            for (var i = 0; i < routes.Length; i++)
            {
                var route = routes[i];
                var ok = false;

                if (string.Equals(route, Neon, StringComparison.Ordinal))
                {
                    ok = true;
                }
                else if (attempt != null)
                {
                    try
                    {
                        ok = attempt(route);
                    }
                    catch (Exception exception)
                    {
                        ok = false;
                        if (log != null)
                        {
                            log("Text: " + route + " threw: " + exception.Message);
                        }
                    }
                }

                _tried.Add(route);
                if (log != null)
                {
                    log("Text: " + route + (ok ? " - used." : " - not usable."));
                }

                if (ok)
                {
                    Route = route;
                    return true;
                }
            }

            return false;
        }

        public string Summary()
        {
            if (UsingNeon)
            {
                return "neon letters, no text library";
            }

            return Route;
        }
    }
}
