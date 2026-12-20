using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// Keeps the first-run report in one small file next to the plugin: written on the first
    /// frame, then once a second for the first ten seconds, then only when what it says
    /// changes. A failure to write is said once in the log and never stops the game.
    /// </summary>
    internal sealed class ReportWriter
    {
        public const string FileName = "report.txt";

        private readonly FirstRunReport _report = new FirstRunReport();
        private readonly ReportClock _clock = new ReportClock();
        private readonly string _path;
        private readonly string _header;
        private readonly string _rollback;
        private readonly Action<string> _log;
        private bool _warned;
        private int _renderedVersion = -1;

        public ReportWriter(string folder, string header, string rollback, Action<string> log)
        {
            _path = Path.Combine(folder, FileName);
            _header = header ?? string.Empty;
            _rollback = rollback ?? string.Empty;
            _log = log;
        }

        public FirstRunReport Report
        {
            get { return _report; }
        }

        public string PathName
        {
            get { return _path; }
        }

        public int Writes
        {
            get { return _clock.Writes; }
        }

        public void Pass(string name, string detail)
        {
            _report.Pass(name, detail);
        }

        public void Fail(string name, string detail)
        {
            _report.Fail(name, detail);
        }

        public void Waiting(string name, string detail)
        {
            _report.Waiting(name, detail);
        }

        /// <summary>1.156.10: true at most once a second; the runtime fills the report only then.</summary>
        public bool RefreshDue(double now)
        {
            return _clock.RefreshDue(now);
        }

        /// <summary>Write the file when it is due. Never throws.</summary>
        public void Tick(double now)
        {
            // 1.156.10: render only when a line changed or the first ten seconds ask for a tick.
            // The old path rebuilt the whole page every frame even when the file was not due.
            var version = _report.Version;
            if (version == _renderedVersion && !_clock.PhaseDue(now))
            {
                return;
            }

            string text;
            try
            {
                text = _report.Render(_header, _rollback);
                _renderedVersion = version;
            }
            catch (Exception)
            {
                return;
            }

            if (!_clock.Due(now, text))
            {
                return;
            }

            try
            {
                string error;
                if (FileResilience.WriteAtomic(_path, text, out error))
                {
                    return;
                }

                if (!_warned)
                {
                    _warned = true;
                    if (_log != null)
                    {
                        _log("Report: could not write " + _path + ": " + error +
                             ". The game and the words carry on.");
                    }
                }
            }
            catch (Exception exception)
            {
                if (!_warned)
                {
                    _warned = true;
                    if (_log != null)
                    {
                        _log("Report: could not write " + _path + ": " + exception.Message +
                             ". The game and the words carry on.");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Is a bloom pass in the loaded game? The sign style relies on the game's own bloom, so
    /// the first-run report says whether one was found by name. Read once, never per frame.
    /// </summary>
    internal static class BloomProbe
    {
        private static string _answer;

        public static string Find()
        {
            if (_answer != null)
            {
                return _answer;
            }

            _answer = "not found in the loaded assemblies";
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var a = 0; a < assemblies.Length; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
                }
                catch (Exception)
                {
                    continue;
                }

                for (var t = 0; t < types.Length; t++)
                {
                    var name = types[t].Name;
                    if (name.IndexOf("AmplifyBloom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("PostProcessLayer", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _answer = "found " + name + " in " + assemblies[a].GetName().Name;
                        return _answer;
                    }
                }
            }

            return _answer;
        }
    }
}
