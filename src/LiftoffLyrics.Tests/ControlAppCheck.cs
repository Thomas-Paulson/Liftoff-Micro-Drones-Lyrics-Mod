using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.73.0 checks for the desktop control app: path discovery, status file reads,
    /// one-line errors, startup guards, high-DPI layout and installer/start docs.
    /// The self-check runs on any OS with temporary folders and no Windows calls.
    /// </summary>
    internal static class ControlAppCheck
    {
        public static void Run()
        {
            Program.Section("desktop control app hardening (1.73.0)");

            var result = ControlAppSelfCheck.Run();
            if (result != null && result.Items != null)
            {
                for (var i = 0; i < result.Items.Count; i++)
                {
                    var item = result.Items[i];
                    Program.Check(item.Passed,
                        "app self-check: " + item.Name +
                        (string.IsNullOrEmpty(item.Detail) ? string.Empty : " (" + item.Detail + ")"));
                }
            }

            Program.Check(result != null && result.Passed && result.Checks > 0 && result.Failures == 0,
                "the control app self-check passes (" +
                (result != null ? result.Checks + " checks, " + result.Failures + " failed" : "null") + ")");

            var root = AppContext.BaseDirectory;
            var program = Read("app/LiftoffLyricsControl/Program.cs");
            var form = Read("app/LiftoffLyricsControl/MainForm.cs").Replace("\r\n", "\n");
            var finder = Read("app/LiftoffLyricsControl/SteamGameFinder.cs");
            var manifest = Read("app/LiftoffLyricsControl/app.manifest");
            var project = Read("app/LiftoffLyricsControl/LiftoffLyricsControl.csproj");
            var paths = Read("src/LiftoffLyrics.Core/ControlAppPaths.cs");

            Program.Check(program.Contains("--selftest") &&
                          program.Contains("ControlAppSelfCheck.Run()") &&
                          program.Contains("ControlAppPaths.FromExplicitFolder") &&
                          program.Contains("SteamGameFinder.FindGameRoots") &&
                          program.Contains("--plugin"),
                "the app has --selftest and --plugin modes and finds the plugin folder at startup");
            Program.Check(program.Contains("Application.ThreadException") &&
                          program.Contains("AppDomain.CurrentDomain.UnhandledException") &&
                          program.Contains("Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)") &&
                          program.Contains("private static void ShowFatal(Exception exception)") &&
                          program.Contains("MessageBox.Show(message, \"Liftoff Lyrics Control\""),
                "startup and UI exceptions show a short one-line message instead of crashing");
            Program.Check(form.Contains("ControlAppPaths.ControlFolder") &&
                          form.Contains("ControlAppPaths.CommandsFolder") &&
                          form.Contains("ControlAppPaths.StatusPath") &&
                          !form.Contains("Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ControlProtocol.FolderName)"),
                "the app uses the shared plugin folder lookup, not only the exe folder");
            Program.Check(form.Contains("ControlStatusReader.Read(_statusPath, now)") &&
                          form.Contains("ControlStatusReadState.Ok") &&
                          form.Contains("ControlStatusReadState.Busy") &&
                          form.Contains("ControlStatusReadState.Invalid") &&
                          form.Contains("ControlStatusReadState.Stale") &&
                          form.Contains("KeepCurrentOrStale(now)") &&
                          form.Contains("catch (Exception exception)") &&
                          form.Contains("Status read failed: "),
                "status reads handle missing, busy, half-written, stale and bad files without crashing");
            var busyStart = form.IndexOf("case ControlStatusReadState.Busy:", StringComparison.Ordinal);
            var busyEnd = busyStart >= 0 ? form.IndexOf("case ControlStatusReadState.Invalid:", busyStart, StringComparison.Ordinal) : -1;
            var busyBody = busyStart >= 0 && busyEnd > busyStart ? form.Substring(busyStart, busyEnd - busyStart) : string.Empty;
            var showNotConnectedStart = form.IndexOf("private void ShowNotConnected(bool gameRunning)", StringComparison.Ordinal);
            var showNotConnectedEnd = showNotConnectedStart >= 0
                ? form.IndexOf("private void ShowPluginFolderMissing()", showNotConnectedStart, StringComparison.Ordinal)
                : -1;
            var showNotConnectedBody = showNotConnectedStart >= 0 && showNotConnectedEnd > showNotConnectedStart
                ? form.Substring(showNotConnectedStart, showNotConnectedEnd - showNotConnectedStart)
                : string.Empty;
            Program.Check(busyBody.Contains("ShowStatusError(ControlAppText.OneLine(result.Message));") &&
                          Read("app/LiftoffLyricsControl/HeadlessProgram.cs").Contains("showStatusError(ControlAppText.OneLine(result.Message));") &&
                          showNotConnectedBody.Contains("_lblFirstRun.Text = \"First run: -\";"),
                "a locked status file shows a plain error line, and a closed game or missing status clears the first-run line too");
            Program.Check(form.Contains("public void ShowErrorLine(string message)") &&
                          form.Contains("ShowErrorLine(\"Command failed: \" + exception.Message)") &&
                          form.Contains("ShowErrorLine(\"Status apply failed: \" + ControlAppText.OneLine(exception.Message))") &&
                          form.Contains("ShowErrorLine(_pathMessage)") &&
                          form.Contains("AutoEllipsis = true") &&
                          form.Contains("UseMnemonic = false"),
                "errors and plugin-folder problems show one short footer line without crashing");
            Program.Check(form.Contains("AutoScaleDimensions = new SizeF(96F, 96F)") &&
                          form.Contains("AutoScaleMode = AutoScaleMode.Dpi") &&
                          form.Contains("AutoScroll = true") &&
                          form.Contains("private void FitToWorkingArea()") &&
                          form.Contains("Screen.FromControl(this).WorkingArea") &&
                          form.Contains("OnLoad(EventArgs e)") &&
                          manifest.Contains("<dpiAware") && manifest.Contains("true</dpiAware>") &&
                          project.Contains("<ApplicationManifest>app.manifest</ApplicationManifest>"),
                "the window scales for high DPI, stays inside the working area and scrolls if needed");
            Program.Check(form.Contains("Game running - waiting for status") &&
                          form.Contains("Plugin folder not found") &&
                          form.Contains("Process.GetProcessesByName(\"Liftoff Micro Drones\")") &&
                          form.Contains("ShowNotConnected(IsGameProcessRunning())") &&
                          form.Contains("private void ShowPluginFolderMissing()"),
                "a running game without a status file yet and a missing plugin folder each show a clear state");
            Program.Check(form.Contains("if (number == null || number.Focused || double.IsNaN(value) || double.IsInfinity(value))") &&
                          form.Contains("if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)") &&
                          form.Contains("var low = (double)number.Minimum;") &&
                          form.Contains("catch\n            {\n            }\n        }\n\n        private void SetInputsEnabled"),
                "bad numeric status values cannot throw in the layout or time display");
            Program.Check(form.Contains("_updating = true;") && form.Contains("_updating = false;") &&
                          form.Contains("finally"),
                "status application still guards the input event handlers");
            Program.Check(finder.Contains("Registry.CurrentUser") &&
                          finder.Contains("Registry.LocalMachine") &&
                          finder.Contains("libraryfolders.vdf") &&
                          finder.Contains("ControlAppPaths.ParseLibraryFoldersVdf") &&
                          finder.Contains("Liftoff Micro Drones"),
                "the app checks Steam registry and library folders when it is not in the game folder");
            Program.Check(paths.Contains("public static PluginFolderLocation FindPluginFolder") &&
                          paths.Contains("public static PluginFolderLocation FromExplicitFolder") &&
                          paths.Contains("public static List<string> ParseLibraryFoldersVdf") &&
                          paths.Contains("public static ControlStatusReadResult Read(string statusPath, double unixNow)") &&
                          paths.Contains("FileShare.ReadWrite | FileShare.Delete") &&
                          paths.Contains("ControlAppText.OneLine"),
                "the shared path and status reader code is stream-safe and testable without Windows");
            Program.Check(project.Contains("ControlAppPaths.cs") &&
                          project.Contains("ControlAppSelfCheck.cs") &&
                          project.Contains("SteamGameFinder.cs") &&
                          project.Contains("<Version>1.161.62</Version>") &&
                          project.Contains("<ApplicationManifest>app.manifest</ApplicationManifest>") &&
                          !project.Contains("SelfContained") &&
                          !project.Contains("PublishSingleFile") &&
                          !project.Contains("UseWPF"),
                "the app project links the shared helpers, manifest and version without extra packages");

            var installer = Read("Install.ps1");
            Program.Check(installer.Contains("Add-InstallFile (Join-Path $payload \"LiftoffLyrics.dll\") (Join-Path $pluginRel \"LiftoffLyrics.dll\") \"LiftoffLyrics.dll\"") &&
                          installer.Contains("Add-InstallFile (Join-Path $payload \"MediaWatcher.ps1\") (Join-Path $pluginRel \"MediaWatcher.ps1\") \"MediaWatcher.ps1\"") &&
                          installer.Contains("Add-InstallFile (Join-Path $payload \"ArchivoBlack-Regular.ttf\") (Join-Path $pluginRel \"ArchivoBlack-Regular.ttf\") \"ArchivoBlack-Regular.ttf\"") &&
                          installer.Contains("Add-InstallFile (Join-Path $payload \"NeonGlyphs.txt\") (Join-Path $pluginRel \"NeonGlyphs.txt\") \"NeonGlyphs.txt\"") &&
                          installer.Contains("Add-InstallFile (Join-Path $payload \"SourceCheck.exe\") (Join-Path $pluginRel \"SourceCheck.exe\") \"SourceCheck.exe\"") &&
                          installer.Contains("Add-InstallFile (Join-Path $payload \"LiftoffLyricsControl.exe\") (Join-Path $pluginRel \"LiftoffLyricsControl.exe\") \"LiftoffLyricsControl.exe\""),
                "the installer copies all six plugin files including the control app");
            var startHere = Read("START-HERE.txt");
            Program.Check(startHere.Contains("INSTALL.bat") &&
                          startHere.Contains("BepInEx\\plugins\\LiftoffLyrics\\LiftoffLyricsControl.exe") &&
                          startHere.Contains("six plugin files") &&
                          startHere.Contains("works without the game open") &&
                          startHere.Contains("Numpad .") && startHere.Contains("F7") &&
                          startHere.Contains("Collect.bat"),
                "START-HERE names the six plugin files, the proof/report keys and the control app");
            var verify = Read("Verify.ps1");
            Program.Check(verify.Contains("LiftoffLyricsControl.exe") &&
                          verify.Contains("Control app"),
                "Verify reports the control app next to the plugin");
            var mouse = Read("src/LiftoffLyrics/MouseWindow.cs");
            Program.Check(mouse.Contains("Palette: ") && !mouse.Contains("Current palette:"),
                "the F2 window shows the palette once, not twice");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
