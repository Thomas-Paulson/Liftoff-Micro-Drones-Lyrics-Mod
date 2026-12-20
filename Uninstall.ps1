# Liftoff Lyrics uninstaller. Double-click UNINSTALL.bat, or drag the game folder onto
# UNINSTALL.bat. It puts every backed-up file back, removes the files the installer added,
# removes the backup folders it made, and changes nothing outside the game folder.

param(
    [string]$GameDir = "",
    [string]$SteamRoot = ""
)

$ErrorActionPreference = "Stop"
$scriptDir = $PSScriptRoot
if ([string]::IsNullOrEmpty($scriptDir)) {
    $scriptDir = (Get-Location).Path
}

function Get-RelativePath {
    param([string]$Root, [string]$Full)
    $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $fullPath = [System.IO.Path]::GetFullPath($Full)
    $sep = [System.IO.Path]::DirectorySeparatorChar
    if ([string]::Equals($fullPath, $rootFull, [System.StringComparison]::OrdinalIgnoreCase)) { return "" }
    $prefix = $rootFull + $sep
    if ($fullPath.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $fullPath.Substring($prefix.Length)
    }
    return $fullPath
}

function Assert-InsideGame {
    param([string]$Root, [string]$Path, [string]$Label)
    $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $sep = [System.IO.Path]::DirectorySeparatorChar
    if (-not $fullPath.StartsWith($rootFull + $sep, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw ($Label + " is outside the game folder: " + $Path)
    }
    return $fullPath
}

# 1.120.0: .NET creates folders without treating [ and ] as wildcards.
function New-DirectorySafe {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return }
    [System.IO.Directory]::CreateDirectory($Path) | Out-Null
}

function Stop-FailPermission {
    $where = $script:targetForMessage
    if ([string]::IsNullOrWhiteSpace($where)) { $where = $script:gameRootForMessage }
    Write-Host ("FAIL  Permission: Cannot write " + $where + " in the game folder " + $script:gameRootForMessage + ". Close LiftoffLyricsControl.exe and the game, then Run UNINSTALL.bat as administrator, or use a folder you can write to. Fix this and run UNINSTALL.bat again.") -ForegroundColor Red
    exit 1
}

# .NET method calls throw MethodInvocationException around the real error, so check
# both the error and its inner exceptions before choosing the permission message.
function Test-PermissionError {
    param($ErrorObject)
    $current = $ErrorObject
    while ($null -ne $current) {
        if ($current -is [System.UnauthorizedAccessException] -or $current -is [System.Security.SecurityException]) { return $true }
        if ($current -is [System.Management.Automation.ErrorRecord]) { $current = $current.Exception } else { $current = $current.InnerException }
    }
    return $false
}

function Write-Pass {
    param([string]$Step, [string]$Detail)
    if ([string]::IsNullOrEmpty($Detail)) {
        Write-Host ("PASS  " + $Step) -ForegroundColor Green
    }
    else {
        Write-Host ("PASS  " + $Step + ": " + $Detail) -ForegroundColor Green
    }
}

function Stop-Fail {
    param([string]$Step, [string]$Detail)
    Write-Host ("FAIL  " + $Step + ": " + $Detail) -ForegroundColor Red
    exit 1
}

$finder = Join-Path $scriptDir "FindGame.ps1"
if (-not (Test-Path -LiteralPath $finder -PathType Leaf)) {
    Stop-Fail "Source files" "FindGame.ps1 not found next to UNINSTALL.bat. Unzip the whole zip into one folder and run UNINSTALL.bat again."
}
. $finder

# 1. The game folder: dragged folder, the folder it sits in, or the Steam registry and libraries.
$found = Find-LiftoffGame -Requested $GameDir -StartDir $scriptDir -SteamRoot $SteamRoot
if (-not [string]::IsNullOrEmpty($found.Problem)) {
    Stop-Fail "Game check" $found.Message
}
$gameRoot = $found.Path
$script:gameRootForMessage = $gameRoot
$script:targetForMessage = $gameRoot
Write-Pass "Game folder" ($gameRoot + " (found by " + $found.FoundBy + ")")
Write-Pass "Game files" "winhttp.dll and BepInEx\core present"

$running = $false
try {
    $running = @(Get-Process -Name "Liftoff Micro Drones" -ErrorAction SilentlyContinue).Count -gt 0
}
catch {
    $running = $false
}
if ($running) {
    Stop-Fail "Game closed" "Liftoff Micro Drones is running. Close the game, then run UNINSTALL.bat again."
}
Write-Pass "Game closed" "Liftoff Micro Drones is not running"

# A running companion app locks the exe, so refuse before restoring or removing files.
$appRunning = $false
try {
    $appRunning = @(Get-Process -Name "LiftoffLyricsControl" -ErrorAction SilentlyContinue).Count -gt 0
}
catch {
    $appRunning = $false
}
if ($appRunning) {
    Stop-Fail "Control app closed" "LiftoffLyricsControl.exe is running. Close it, then run UNINSTALL.bat again."
}
Write-Pass "Control app closed" "LiftoffLyricsControl.exe is not running"

# 2. Read every backup folder and check every backup file before changing anything.
$bepDir = Join-Path $gameRoot "BepInEx"
$allBackups = @()
if (Test-Path -LiteralPath $bepDir -PathType Container) {
    $allBackups = @(Get-ChildItem -LiteralPath $bepDir -Directory -Filter "LiftoffLyrics-backup-*" -ErrorAction SilentlyContinue |
        Sort-Object -Property @{
            Expression = {
                $rest = $_.Name.Substring("LiftoffLyrics-backup-".Length)
                if ($rest -match '^(\d{8}-\d{6})(?:-(\d+))?$') {
                    $suffix = 1
                    if ($matches[2]) { $suffix = [int]$matches[2] }
                    return ([long]($matches[1].Replace('-', '')) * 100000L + $suffix)
                }
                return [long]0
            }
            Descending = $true
        })
}

$validBackups = New-Object 'System.Collections.Generic.List[object]'
foreach ($dir in $allBackups) {
    $manifestPath = Join-Path $dir.FullName "manifest.txt"
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { continue }
    try {
        $lines = @(Get-Content -LiteralPath $manifestPath -Encoding UTF8 -ErrorAction Stop)
    }
    catch {
        Stop-Fail "Restore" ("backup manifest could not be read in " + (Get-RelativePath $gameRoot $dir.FullName) + ": " + $_.Exception.Message)
    }
    if ($lines.Count -eq 0 -or $lines[0].Trim() -ne "LiftoffLyrics-backup-v1") { continue }

    $entries = New-Object 'System.Collections.Generic.List[object]'
    for ($i = 1; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $parts = $line.Split('|')
        if ($parts[0] -eq "file" -and $parts.Length -eq 3) {
            $rel = $parts[1]
            $backupRel = $parts[2]
            try {
                $dest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $rel) "manifest path"
                $backupFile = Assert-InsideGame $dir.FullName (Join-Path (Join-Path $dir.FullName "files") $backupRel) "backup path"
            }
            catch {
                Stop-Fail "Restore" ($_.Exception.Message + " Nothing was changed.")
            }
            if (-not (Test-Path -LiteralPath $backupFile -PathType Leaf)) {
                Stop-Fail "Restore" ("backup file missing: " + $backupRel + " in " + $dir.Name + ". Nothing was changed.")
            }
            $entries.Add(@{ Kind = "file"; Relative = $rel; Backup = $backupFile })
        }
        elseif ($parts[0] -eq "new" -and $parts.Length -eq 2) {
            $rel = $parts[1]
            try {
                Assert-InsideGame $gameRoot (Join-Path $gameRoot $rel) "manifest path" | Out-Null
            }
            catch {
                Stop-Fail "Restore" ($_.Exception.Message + " Nothing was changed.")
            }
            $entries.Add(@{ Kind = "new"; Relative = $rel })
        }
        elseif ($parts[0] -eq "dir" -and $parts.Length -eq 2) {
            $rel = $parts[1]
            try {
                Assert-InsideGame $gameRoot (Join-Path $gameRoot $rel) "manifest path" | Out-Null
            }
            catch {
                Stop-Fail "Restore" ($_.Exception.Message + " Nothing was changed.")
            }
            $entries.Add(@{ Kind = "dir"; Relative = $rel })
        }
        else {
            Stop-Fail "Restore" ("manifest line not understood in " + $dir.Name + ": " + $line + ". Nothing was changed.")
        }
    }
    $validBackups.Add(@{ Dir = $dir; Entries = $entries })
}

if ($validBackups.Count -eq 0) {
    $pluginsRoot = Join-Path (Join-Path $gameRoot "BepInEx") "plugins"
    $pluginFolder = Join-Path $pluginsRoot "LiftoffLyrics"
    $installedNames = @("LiftoffLyrics.dll", "SourceCheck.exe", "LiftoffLyricsControl.exe", "MediaWatcher.ps1", "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt")
    $installedLeft = $false
    foreach ($installedName in $installedNames) {
        if (Test-Path -LiteralPath (Join-Path $pluginFolder $installedName) -PathType Leaf) { $installedLeft = $true }
        if (Test-Path -LiteralPath (Join-Path $pluginsRoot $installedName) -PathType Leaf) { $installedLeft = $true }
    }
    if (-not $installedLeft) {
        Write-Host "Liftoff Lyrics is not installed in this game folder."
        Write-Host "Nothing to remove. Music, lyrics, LyricOffsets.txt, Songs.txt, logs and control were left in place."
        Write-Pass "Backup" "no Liftoff Lyrics backup found; nothing was changed"
        Write-Pass "Done" "Liftoff Lyrics is not installed; nothing to remove"
        exit 0
    }
    Write-Host "No Liftoff Lyrics backup folder was found in BepInEx."
    Write-Host "Nothing was removed. If you copied the plugin folder by hand, delete this folder:"
    Write-Host ("  " + $pluginFolder)
    Write-Host "Keep Music, lyrics, LyricOffsets.txt and Songs.txt if you still want them."
    Write-Pass "Backup" "no Liftoff Lyrics backup found; nothing was changed"
    Write-Pass "Done" "nothing to remove"
    exit 0
}
Write-Pass "Backup" ($validBackups.Count.ToString() + " backup folder(s) found in BepInEx")

# 3. Replay backups newest first, so the oldest backup wins and the folder returns to
#    the state before the first install. Every path was checked to be inside the game folder.
$touched = New-Object 'System.Collections.Generic.List[string]'
$touchedSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$makeDirs = New-Object 'System.Collections.Generic.List[object]'
$dirSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

function Add-Touched {
    param([string]$Relative)
    if ($touchedSet.Add($Relative)) { $touched.Add($Relative) }
}

# Restore one file through a temp copy, so a closed window or a failed copy never
# leaves the old file half written. A read-only destination is made writable first.
function Restore-FileAtomic {
    param([string]$Source, [string]$Destination)
    $temp = $Destination + ".restore"
    try {
        if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) }
        [System.IO.File]::Copy($Source, $temp, $true)
        if ([System.IO.File]::Exists($Destination)) {
            try { (Get-Item -LiteralPath $Destination -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
            try {
                [System.IO.File]::Replace($temp, $Destination, $null)
            }
            catch {
                try { (Get-Item -LiteralPath $Destination -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
                [System.IO.File]::Delete($Destination)
                [System.IO.File]::Move($temp, $Destination)
            }
        }
        else {
            [System.IO.File]::Move($temp, $Destination)
        }
    }
    catch {
        try { if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) } } catch { }
        throw
    }
}

# Before restoring or removing anything, check every target folder can be written
# and every target file can be opened for write. A read-only folder or a locked file
# then stops the uninstall before any file changes, so the folder stays usable.
$preflightError = $null
$preflightTarget = $gameRoot
$probePaths = New-Object 'System.Collections.Generic.List[string]'
$probeDirs = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
try {
    foreach ($backup in $validBackups) {
        if ($probeDirs.Add($bepDir)) {
            $probe = Join-Path $bepDir (".liftoff-write-test-" + [guid]::NewGuid().ToString("N"))
            $probePaths.Add($probe)
            $script:targetForMessage = $bepDir
            [System.IO.File]::WriteAllText($probe, "")
            [System.IO.File]::Delete($probe)
        }
        foreach ($entry in $backup.Entries) {
            $dest = Join-Path $gameRoot $entry.Relative
            $script:targetForMessage = $dest
            if ($entry.Kind -eq "file" -or $entry.Kind -eq "new") {
                $parent = Split-Path -Parent $dest
                $probeDir = $parent
                while (-not [string]::IsNullOrEmpty($probeDir) -and -not (Test-Path -LiteralPath $probeDir -PathType Container)) {
                    $probeDir = Split-Path -Parent $probeDir
                }
                if (-not [string]::IsNullOrEmpty($probeDir) -and $probeDirs.Add($probeDir)) {
                    $probe = Join-Path $probeDir (".liftoff-write-test-" + [guid]::NewGuid().ToString("N"))
                    $probePaths.Add($probe)
                    $script:targetForMessage = $probeDir
                    [System.IO.File]::WriteAllText($probe, "")
                    [System.IO.File]::Delete($probe)
                }
                $script:targetForMessage = $dest
                if ([System.IO.File]::Exists($dest)) {
                    try { (Get-Item -LiteralPath $dest -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
                    $probeStream = [System.IO.File]::Open($dest, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
                    $probeStream.Dispose()
                }
            }
        }
    }
}
catch {
    $preflightError = $_.Exception
    $preflightTarget = $script:targetForMessage
}
finally {
    foreach ($probe in $probePaths) {
        try { if ([System.IO.File]::Exists($probe)) { [System.IO.File]::Delete($probe) } } catch { }
    }
}
if ($null -ne $preflightError) {
    $script:targetForMessage = $preflightTarget
    if (Test-PermissionError $preflightError) { Stop-FailPermission }
    Stop-Fail "Write check" ("Cannot restore or remove " + $preflightTarget + " in the game folder: " + $preflightError.Message + " Close LiftoffLyricsControl.exe and the game, then try again. No files were changed.")
}

try {
    foreach ($backup in $validBackups) {
        foreach ($entry in $backup.Entries) {
            $dest = Join-Path $gameRoot $entry.Relative
            $script:targetForMessage = $dest
            if ($entry.Kind -eq "file") {
                $parent = Split-Path -Parent $dest
                if (-not [string]::IsNullOrEmpty($parent)) {
                    New-DirectorySafe $parent
                }
                Restore-FileAtomic $entry.Backup $dest
                Add-Touched $entry.Relative
            }
            elseif ($entry.Kind -eq "new") {
                if (Test-Path -LiteralPath $dest -PathType Leaf) {
                    try { (Get-Item -LiteralPath $dest -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
                    Remove-Item -LiteralPath $dest -Force
                }
                Add-Touched $entry.Relative
            }
            elseif ($entry.Kind -eq "dir") {
                if ($dirSet.Add($entry.Relative)) {
                    $makeDirs.Add($entry.Relative)
                }
            }
        }
    }
}
catch {
    $failedTarget = $script:targetForMessage
    if (Test-PermissionError $_.Exception) { Stop-FailPermission }
    Stop-Fail "Restore" ("Cannot restore or remove " + $failedTarget + ": " + $_.Exception.Message + " Some files may already be restored. Fix the problem, then run UNINSTALL.bat again. The backup folders were kept for another try.")
}

$removedBackups = 0
foreach ($backup in $validBackups) {
    $backupRel = Get-RelativePath $gameRoot $backup.Dir.FullName
    $script:targetForMessage = $backup.Dir.FullName
    try {
        Remove-Item -LiteralPath $backup.Dir.FullName -Recurse -Force
    }
    catch {
        if (Test-PermissionError $_.Exception) { Stop-FailPermission }
        Stop-Fail "Clean up" ("could not remove backup folder " + $backupRel + ": " + $_.Exception.Message)
    }
    $removedBackups++
    Write-Host ("Removed   " + $backupRel + " (backup folder)")
}

# Remove only folders the installer itself created, and only when they are now empty.
$dirList = @($makeDirs | Sort-Object { $_.Length } -Descending)
$removedDirs = 0
foreach ($relDir in $dirList) {
    $full = Join-Path $gameRoot $relDir
    if (-not (Test-Path -LiteralPath $full -PathType Container)) { continue }
    # 1.156.25: keep the player's Music and lyrics folders even when this uninstall
    # emptied them and the installer made them on a clean setup.
    $dirLeaf = Split-Path -Leaf $full
    $dirParent = Split-Path -Leaf (Split-Path -Parent $full)
    if (($dirLeaf -ieq "Music" -or $dirLeaf -ieq "lyrics") -and $dirParent -ieq "LiftoffLyrics") {
        Write-Host ("Kept      " + $relDir + " (user folder)")
        continue
    }
    $children = @(Get-ChildItem -LiteralPath $full -Force -ErrorAction SilentlyContinue)
    if ($children.Count -eq 0) {
        $script:targetForMessage = $full
        try {
            Remove-Item -LiteralPath $full -Force
            $removedDirs++
            Write-Host ("Removed   " + $relDir + " (empty folder)")
        }
        catch {
        }
    }
}

$removedFiles = 0
$restoredFiles = 0
$sortedTouched = @($touched | Sort-Object)
foreach ($rel in $sortedTouched) {
    $dest = Join-Path $gameRoot $rel
    if (Test-Path -LiteralPath $dest -PathType Leaf) {
        $restoredFiles++
        Write-Host ("Restored  " + $rel)
    }
    else {
        $removedFiles++
        Write-Host ("Removed   " + $rel)
    }
}

Write-Pass "Uninstall" ($removedFiles.ToString() + " file(s) removed, " + $restoredFiles.ToString() +
    " file(s) restored, " + $removedBackups.ToString() + " backup folder(s) removed, " +
    $removedDirs.ToString() + " empty folder(s) removed")
Write-Pass "Done" ("Liftoff Lyrics removed from " + $gameRoot)
exit 0
