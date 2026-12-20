using System;
using System.Collections.Generic;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.38: one background worker for small file writes that must not hold a game
    /// frame. The order of queued work is kept, and Flush waits for pending work so a
    /// shutdown does not lose the last report or cache.
    /// </summary>
    public static class BackgroundFileWriter
    {
        private static readonly object Gate = new object();
        private static readonly Queue<Action> Work = new Queue<Action>(32);
        private static Thread _thread;
        private static bool _busy;
        private static bool _failureLogged;

        /// <summary>
        /// 1.156.39: called once when a background write fails (for example a full disk or
        /// read-only folder), so the fault leaves one plain line and the game keeps going.
        /// </summary>
        public static Action<string> OnError { get; set; }

        public static void ReportError(string error)
        {
            if (_failureLogged)
            {
                return;
            }

            _failureLogged = true;
            var callback = OnError;
            if (callback == null)
            {
                return;
            }

            try
            {
                callback("A background file write failed (" +
                         (string.IsNullOrEmpty(error) ? "the file could not be written" : error) +
                         "); the game keeps running.");
            }
            catch (Exception)
            {
                // A logger that fails must never stop the worker or the game.
            }
        }

        public static void Queue(Action write)
        {
            if (write == null)
            {
                return;
            }

            lock (Gate)
            {
                Work.Enqueue(write);
                if (_thread == null)
                {
                    _thread = new Thread(Run);
                    _thread.IsBackground = true;
                    _thread.Name = "LiftoffLyrics file writer";
                    _thread.Start();
                }

                Monitor.Pulse(Gate);
            }
        }

        /// <summary>Wait until all queued writes have run, or the timeout passes.</summary>
        public static bool Flush(int timeoutMilliseconds)
        {
            var deadline = Environment.TickCount + (timeoutMilliseconds < 1 ? 1 : timeoutMilliseconds);
            lock (Gate)
            {
                while (_busy || Work.Count > 0)
                {
                    var left = deadline - Environment.TickCount;
                    if (left <= 0)
                    {
                        return false;
                    }

                    Monitor.Wait(Gate, left);
                }

                return true;
            }
        }

        private static void Run()
        {
            while (true)
            {
                Action next;
                lock (Gate)
                {
                    while (Work.Count == 0)
                    {
                        Monitor.Wait(Gate);
                    }

                    next = Work.Dequeue();
                    _busy = true;
                }

                try
                {
                    next();
                }
                catch (Exception exception)
                {
                    // A failed background write must never stop the game or the worker.
                    ReportError(exception.Message);
                }

                lock (Gate)
                {
                    _busy = false;
                    Monitor.PulseAll(Gate);
                }
            }
        }
    }
}
