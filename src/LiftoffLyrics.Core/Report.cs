using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>How one line of the first-run report stands.</summary>
    public enum ReportState
    {
        Waiting,
        Pass,
        Fail,
        NotFound
    }

    /// <summary>One line of the report: an item, its state, and what was found.</summary>
    public struct ReportItem
    {
        public string Name;
        public ReportState State;
        public string Detail;
    }

    /// <summary>
    /// The first-run report: one line per item, PASS, FAIL or WAITING, about twenty lines.
    /// It is what he sends when something looks wrong, so it says what the mod sees and what
    /// it does not see yet.
    /// </summary>
    public sealed class FirstRunReport
    {
        /// <summary>Most lines under the header. Items past this are not shown.</summary>
        public const int MaxItems = 64;

        private readonly List<ReportItem> _items = new List<ReportItem>(24);
        private readonly Dictionary<string, int> _index =
            new Dictionary<string, int>(StringComparer.Ordinal);

        public int Count
        {
            get { return _items.Count; }
        }

        /// <summary>1.156.10: rises only when a line really changed, so a steady report does not re-render.</summary>
        public int Version { get; private set; }

        public List<ReportItem> Items
        {
            get { return _items; }
        }

        /// <summary>Set one line. The same name twice replaces the line instead of repeating it.</summary>
        public void Set(string name, ReportState state, string detail)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            var item = new ReportItem
            {
                Name = name,
                State = state,
                Detail = detail ?? string.Empty
            };

            int index;
            if (_index.TryGetValue(name, out index))
            {
                var old = _items[index];
                if (old.State == item.State &&
                    string.Equals(old.Detail, item.Detail, StringComparison.Ordinal))
                {
                    return;
                }

                _items[index] = item;
                Version++;
                return;
            }

            if (_items.Count >= MaxItems)
            {
                return;
            }

            _index[name] = _items.Count;
            _items.Add(item);
            Version++;
        }

        public void Pass(string name, string detail)
        {
            Set(name, ReportState.Pass, detail);
        }

        public void Fail(string name, string detail)
        {
            Set(name, ReportState.Fail, detail);
        }

        public void Waiting(string name, string detail)
        {
            Set(name, ReportState.Waiting, detail);
        }

        public void NotFound(string name, string detail)
        {
            Set(name, ReportState.NotFound, detail);
        }

        public ReportState StateOf(string name)
        {
            int index;
            if (name != null && _index.TryGetValue(name, out index))
            {
                return _items[index].State;
            }

            return ReportState.Waiting;
        }

        public bool HasFault
        {
            get { return HasFaultOtherThan(null); }
        }

        /// <summary>True when a FAIL line exists other than the named one.</summary>
        public bool HasFaultOtherThan(string name)
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (_items[i].State == ReportState.Fail &&
                    (string.IsNullOrEmpty(name) || !string.Equals(_items[i].Name, name, StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The whole page: a header, one line per item, a rollback line.</summary>
        public string Render(string header, string rollback)
        {
            var text = new StringBuilder(768);
            if (!string.IsNullOrEmpty(header))
            {
                text.AppendLine(header);
            }

            for (var i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                text.Append(StateName(item.State)).Append("  ")
                    .Append(item.Name ?? string.Empty);
                if (!string.IsNullOrEmpty(item.Detail))
                {
                    text.Append(": ").Append(item.Detail);
                }

                text.AppendLine();
            }

            if (!string.IsNullOrEmpty(rollback))
            {
                text.AppendLine(rollback);
            }

            return text.ToString();
        }

        public static string StateName(ReportState state)
        {
            switch (state)
            {
                case ReportState.Pass:
                    return "PASS";
                case ReportState.Fail:
                    return "FAIL";
                case ReportState.NotFound:
                    return "NOT FOUND";
                default:
                    return "WAITING";
            }
        }
    }

    /// <summary>
    /// When to write the report: on the first frame, then once a second for the first ten
    /// seconds, and after that only when what it says changes.
    /// </summary>
    public sealed class ReportClock
    {
        /// <summary>Seconds at the start during which the report keeps refreshing.</summary>
        public const double FirstPhase = 10.0;

        private double _start = -1.0;
        private double _lastWrite = -1000.0;
        private string _lastText;

        public int Writes { get; private set; }

        public double StartedAt
        {
            get { return _start; }
        }

        /// <summary>Seconds between fills while the report is being refreshed.</summary>
        public const double RefreshSeconds = 1.0;

        private double _lastRefresh = -1.0;

        /// <summary>1.156.10: true at most once a second, so the report is filled at 1 Hz not every frame.</summary>
        public bool RefreshDue(double now)
        {
            if (_lastRefresh >= 0.0 && now - _lastRefresh < RefreshSeconds)
            {
                return false;
            }

            _lastRefresh = now;
            return true;
        }

        /// <summary>1.156.10: true when the first ten seconds ask for a fresh page even without a version change.</summary>
        public bool PhaseDue(double now)
        {
            if (_start < 0.0)
            {
                _start = now;
            }

            return now - _start < FirstPhase && now - _lastWrite >= 1.0;
        }

        /// <summary>True when the file should be written now.</summary>
        public bool Due(double now, string text)
        {
            if (_start < 0.0)
            {
                _start = now;
            }

            if (now - _start < FirstPhase)
            {
                if (now - _lastWrite >= 1.0)
                {
                    Accept(now, text);
                    return true;
                }

                return false;
            }

            if (!string.Equals(_lastText, text, StringComparison.Ordinal))
            {
                Accept(now, text);
                return true;
            }

            return false;
        }

        private void Accept(double now, string text)
        {
            _lastWrite = now;
            _lastText = text;
            Writes++;
        }
    }
}
