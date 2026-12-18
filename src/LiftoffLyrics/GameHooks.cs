using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The optional Harmony hook layer. It always runs the reflection self-check first, even
    /// when patching is skipped or fails. Patching is all-or-nothing: if one target is not
    /// found or any patch throws, every patch is removed and the runtime uses its polling
    /// route (Camera.main read in Update; Windows media session on its worker thread).
    /// </summary>
    internal sealed class GameHooks : IDisposable
    {
        private const string HarmonyId = "com.freebuff.liftofflyrics.hooks";
        private static GameHooks _active;

        private readonly Action<string> _log;
        private Harmony _harmony;
        private bool _tried;

        public GameHooks(Action<string> log)
        {
            _log = log;
            Checks = new List<HookCheckResult>();
            StatusLine = "not checked yet";
        }

        public List<HookCheckResult> Checks { get; private set; }
        public bool Patched { get; private set; }
        public bool Polling
        {
            get { return !Patched; }
        }

        public string StatusLine { get; private set; }
        public Action<Camera> CameraSeen { get; set; }

        public static List<HookCheckResult> RunSelfCheck()
        {
            var assemblies = new List<Assembly>();
            try
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly != null && !assemblies.Contains(assembly))
                    {
                        assemblies.Add(assembly);
                    }
                }

                // Make sure the Unity camera assembly is in the list even before another
                // method touches a Unity type.
                var cameraAssembly = typeof(Camera).Assembly;
                if (!assemblies.Contains(cameraAssembly))
                {
                    assemblies.Add(cameraAssembly);
                }
            }
            catch (Exception)
            {
                // Whatever is loaded is what the check looks at.
            }

            return HookSelfCheck.Run(HookTargets.All(), assemblies);
        }

        public bool Install(bool enablePatches)
        {
            Uninstall();
            _tried = true;
            Checks = RunSelfCheck();
            for (var i = 0; i < Checks.Count; i++)
            {
                var check = Checks[i];
                if (_log != null)
                {
                    if (check.Found)
                    {
                        _log(check.Line);
                    }
                    else
                    {
                        _log(check.Line);
                    }
                }
            }

            if (!enablePatches)
            {
                Patched = false;
                StatusLine = "off by request; polling path active (camera MainCamera in Update, media on its thread)";
                _active = this;
                return false;
            }

            var targets = HookTargets.All();
            if (Checks.Count == 0 || Checks.Count != targets.Count || !DrawPaths.AllPass(Checks))
            {
                var missing = "the self-check did not report PASS";
                for (var i = 0; i < Checks.Count; i++)
                {
                    if (Checks[i] == null || !Checks[i].Found || Checks[i].Method == null ||
                        !string.Equals(Checks[i].State, "PASS", StringComparison.Ordinal))
                    {
                        missing = Checks[i] != null && Checks[i].Target != null
                            ? Checks[i].Target.Id + " NOT PASS"
                            : "a hook target NOT PASS";
                        break;
                    }
                }

                Patched = false;
                StatusLine = "off: " + missing + "; polling path active";
                _active = this;
                return false;
            }

            try
            {
                var prefix = typeof(CameraHookPrefix).GetMethod("Prefix",
                    BindingFlags.Public | BindingFlags.Static);
                if (prefix == null)
                {
                    throw new MissingMethodException("camera hook prefix was not found");
                }

                _harmony = new Harmony(HarmonyId);
                for (var i = 0; i < Checks.Count; i++)
                {
                    _harmony.Patch(Checks[i].Method, prefix: new HarmonyMethod(prefix));
                }

                Patched = true;
                _active = this;
                StatusLine = "patched " + Checks.Count + "/" + Checks.Count + " hook(s)";
                return true;
            }
            catch (Exception exception)
            {
                try
                {
                    if (_harmony != null)
                    {
                        _harmony.UnpatchSelf();
                    }
                }
                catch (Exception)
                {
                    // Rollback is best effort; the polling route does not use any patch.
                }

                _harmony = null;
                Patched = false;
                _active = null;
                StatusLine = "off: patch failed: " + OneLine(exception.Message) + "; polling path active";
                return false;
            }
        }

        /// <summary>The Harmony prefix calls here. Nothing it does may reach the game.</summary>
        public static void CameraHook(Camera camera)
        {
            try
            {
                var hooks = _active;
                var handler = hooks != null ? hooks.CameraSeen : null;
                if (handler != null && camera != null)
                {
                    handler(camera);
                }
            }
            catch (Exception)
            {
                // A camera callback fault must never enter the render loop.
            }
        }

        public void Uninstall()
        {
            try
            {
                if (_harmony != null)
                {
                    _harmony.UnpatchSelf();
                }
            }
            catch (Exception)
            {
                // The game exits cleanly either way.
            }

            _harmony = null;
            Patched = false;
            if (_active == this)
            {
                _active = null;
            }
        }

        public void Dispose()
        {
            Uninstall();
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "unknown error";
            }

            return text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        public static class CameraHookPrefix
        {
            public static void Prefix(Camera __0)
            {
                GameHooks.CameraHook(__0);
            }
        }
    }
}
