# Liftoff Lyrics one-click installer. Double-click INSTALL.bat, or drag the game folder
# onto INSTALL.bat. Everything this script changes is inside the game folder. Anything
# it replaces is saved first in BepInEx\LiftoffLyrics-backup-<date>\.
# A second install on the same day gets a -2, -3 ... suffix and never overwrites an
# earlier backup. After a good install only the newest 5 backup folders are kept.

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

function Get-FileVersionText {
    param([string]$Path)
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path)
        if (-not [string]::IsNullOrWhiteSpace($info.FileVersion)) { return $info.FileVersion }
        if (-not [string]::IsNullOrWhiteSpace($info.ProductVersion)) { return $info.ProductVersion }
    }
    catch {
    }
    return "unknown"
}

function Get-NormalizedVersion {
    param([string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) { return "" }
    $parts = @($Text.Trim().Split('.'))
    while ($parts.Count -gt 3 -and $parts[$parts.Count - 1] -eq "0") {
        $parts = @($parts[0..($parts.Count - 2)])
    }
    return ($parts -join ".")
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

function Get-Sha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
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
    Write-Host ("FAIL  Permission: Cannot write " + $where + " in the game folder " + $script:gameRootForMessage + ". Close the game and LiftoffLyricsControl.exe, then run INSTALL.bat as administrator, or move the game to a folder you can write to. Fix this and run INSTALL.bat again.") -ForegroundColor Red
    exit 1
}

function Get-BackupFolderName {
    param([datetime]$When, [int]$Suffix = 1)
    $name = "LiftoffLyrics-backup-" + $When.ToString("yyyyMMdd-HHmmss", [System.Globalization.CultureInfo]::InvariantCulture)
    if ($Suffix -gt 1) { $name = $name + "-" + $Suffix }
    return $name
}

function Get-BackupSortKey {
    param([string]$Name)
    if ([string]::IsNullOrWhiteSpace($Name)) { return [long]0 }
    $trimmed = $Name.Trim().TrimEnd('/', '\')
    $slash = $trimmed.LastIndexOfAny(@('/', '\'))
    if ($slash -ge 0) { $trimmed = $trimmed.Substring($slash + 1) }
    if (-not $trimmed.StartsWith('LiftoffLyrics-backup-', [System.StringComparison]::OrdinalIgnoreCase)) { return [long]0 }
    $rest = $trimmed.Substring('LiftoffLyrics-backup-'.Length)
    if ($rest -notmatch '^(\d{8})-(\d{6})(?:-(\d+))?$') { return [long]0 }
    $suffix = 1
    if ($Matches.Count -gt 3 -and $Matches[3]) {
        $suffix = 0
        if (-not [int]::TryParse($Matches[3], [ref]$suffix) -or $suffix -lt 1) { return [long]0 }
    }
    return [long]::Parse($Matches[1] + $Matches[2], [System.Globalization.CultureInfo]::InvariantCulture) * 100000L + $suffix
}

function Test-ProtectedRelativePath {
    param([string]$Relative)
    if ([string]::IsNullOrWhiteSpace($Relative)) { return $false }
    $norm = $Relative.Replace('/', '\').TrimStart([char]'\').ToLowerInvariant()
    if ($norm -eq 'bepinex\config' -or $norm.StartsWith('bepinex\config\')) { return $true }
    $prefix = 'bepinex\plugins\liftofflyrics\'
    $inside = $norm
    if ($norm.StartsWith($prefix)) { $inside = $norm.Substring($prefix.Length) }
    if ($inside -eq 'lyricoffsets.txt' -or $inside -eq 'songs.txt') { return $true }
    foreach ($name in @('music', 'lyrics', 'logs', 'control')) {
        if ($inside -eq $name -or $inside.StartsWith($name + '\')) { return $true }
    }
    foreach ($name in @('cache', 'songs')) {
        if ($inside -eq $name -or $inside.StartsWith($name + '\')) { return $true }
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
    Stop-Fail "Source files" "FindGame.ps1 not found next to INSTALL.bat. Unzip the whole zip into one folder and run INSTALL.bat again."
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
$bepDll = Join-Path (Join-Path (Join-Path $gameRoot "BepInEx") "core") "BepInEx.dll"
$bepVersion = Get-FileVersionText $bepDll
$bepMatch = [regex]::Match($bepVersion, '^(\d+)\.(\d+)')
if (-not $bepMatch.Success -or $bepMatch.Groups[1].Value -ne "5" -or $bepMatch.Groups[2].Value -ne "4") {
    Stop-Fail "BepInEx version" ("BepInEx 5.4.23.3 is required, and this game folder has BepInEx version " + $bepVersion + ". Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3, install it into the game folder, then run INSTALL.bat again. Nothing was changed.")
}
Write-Pass "Game files" ("winhttp.dll and BepInEx\core present; BepInEx " + $bepVersion)

# 2. The game must be closed before any file is replaced.
$running = $false
try {
    $running = @(Get-Process -Name "Liftoff Micro Drones" -ErrorAction SilentlyContinue).Count -gt 0
}
catch {
    $running = $false
}
if ($running) {
    Stop-Fail "Game closed" "Liftoff Micro Drones is running. Close the game, then run INSTALL.bat again."
}
Write-Pass "Game closed" "Liftoff Micro Drones is not running"

# The companion app is replaced too; a running copy locks the exe and would stop the
# install halfway through the file list.
$appRunning = $false
try {
    $appRunning = @(Get-Process -Name "LiftoffLyricsControl" -ErrorAction SilentlyContinue).Count -gt 0
}
catch {
    $appRunning = $false
}
if ($appRunning) {
    Stop-Fail "Control app closed" "LiftoffLyricsControl.exe is running. Close it, then run INSTALL.bat again."
}
Write-Pass "Control app closed" "LiftoffLyricsControl.exe is not running"

# 3. Source files: plugin payload, docs and the sample lyric.
$payload = Join-Path (Join-Path (Join-Path $scriptDir "BepInEx") "plugins") "LiftoffLyrics"
$pluginRel = Join-Path (Join-Path "BepInEx" "plugins") "LiftoffLyrics"
$docsRel = Join-Path $pluginRel "docs"

$files = New-Object 'System.Collections.Generic.List[object]'
$seenRel = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

function Add-InstallFile {
    param([string]$Source, [string]$Relative, [string]$Label, [switch]$AllowNew)
    if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
        Stop-Fail "Source files" ($Label + " not found in the unzipped folder. Unzip the whole zip into one folder and run INSTALL.bat again.")
    }
    if ((Test-ProtectedRelativePath $Relative) -and -not $AllowNew) {
        Stop-Fail "Protected file" ("refusing to write " + $Relative)
    }
    if ($seenRel.Add($Relative)) {
        $files.Add(@{ Source = $Source; Relative = $Relative; Label = $Label; AllowNew = [bool]$AllowNew })
    }
}

Add-InstallFile (Join-Path $payload "LiftoffLyrics.dll") (Join-Path $pluginRel "LiftoffLyrics.dll") "LiftoffLyrics.dll"
Add-InstallFile (Join-Path $payload "MediaWatcher.ps1") (Join-Path $pluginRel "MediaWatcher.ps1") "MediaWatcher.ps1"
Add-InstallFile (Join-Path $payload "ArchivoBlack-Regular.ttf") (Join-Path $pluginRel "ArchivoBlack-Regular.ttf") "ArchivoBlack-Regular.ttf"
Add-InstallFile (Join-Path $payload "NeonGlyphs.txt") (Join-Path $pluginRel "NeonGlyphs.txt") "NeonGlyphs.txt"
Add-InstallFile (Join-Path $payload "SourceCheck.exe") (Join-Path $pluginRel "SourceCheck.exe") "SourceCheck.exe"
Add-InstallFile (Join-Path $payload "LiftoffLyricsControl.exe") (Join-Path $pluginRel "LiftoffLyricsControl.exe") "LiftoffLyricsControl.exe"

$rootDocs = @("START-HERE.txt", "README.md", "SETTINGS.md", "QUICKSTART.md")
foreach ($docName in $rootDocs) {
    Add-InstallFile (Join-Path $scriptDir $docName) (Join-Path $docsRel $docName) $docName
}

$docsFolder = Join-Path $scriptDir "docs"
if (Test-Path -LiteralPath $docsFolder -PathType Container) {
    foreach ($doc in (Get-ChildItem -LiteralPath $docsFolder -File -Filter "*.md" -ErrorAction SilentlyContinue | Sort-Object Name)) {
        Add-InstallFile $doc.FullName (Join-Path $docsRel $doc.Name) ("docs\" + $doc.Name)
    }
}

$lyricsRel = Join-Path $pluginRel "lyrics"
$lyricsDir = Join-Path $gameRoot $lyricsRel
$existingLyrics = @()
if (Test-Path -LiteralPath $lyricsDir -PathType Container) {
    $existingLyrics = @(Get-ChildItem -LiteralPath $lyricsDir -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -in ".lrc", ".srt", ".vtt", ".txt" })
}
$musicRel = Join-Path $pluginRel "Music"
$musicDir = Join-Path $gameRoot $musicRel
$existingMusic = @()
if (Test-Path -LiteralPath $musicDir -PathType Container) {
    $existingMusic = @(Get-ChildItem -LiteralPath $musicDir -File -ErrorAction SilentlyContinue)
}
# Old default folders are kept and the game migrates them safely on first start.
# Count their files so example.lrc is not added over an existing old library.
foreach ($oldDirName in @('Cache', 'Lyrics')) {
    $oldDir = Join-Path $gameRoot (Join-Path $pluginRel $oldDirName)
    if (Test-Path -LiteralPath $oldDir -PathType Container) {
        $existingLyrics += @(Get-ChildItem -LiteralPath $oldDir -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.Extension -in '.lrc', '.srt', '.vtt', '.txt', '.json' })
    }
}
$oldSongsDir = Join-Path $gameRoot (Join-Path $pluginRel 'Songs')
if (Test-Path -LiteralPath $oldSongsDir -PathType Container) {
    $existingMusic += @(Get-ChildItem -LiteralPath $oldSongsDir -Recurse -File -ErrorAction SilentlyContinue)
}
$sampleSource = Join-Path $payload "example.lrc"
$samplePayload = Join-Path (Join-Path $payload "lyrics") "example.lrc"
if (Test-Path -LiteralPath $samplePayload -PathType Leaf) { $sampleSource = $samplePayload }
if ($existingLyrics.Count -eq 0 -and $existingMusic.Count -eq 0 -and (Test-Path -LiteralPath $sampleSource -PathType Leaf)) {
    Add-InstallFile $sampleSource (Join-Path $lyricsRel "example.lrc") "lyrics\example.lrc" -AllowNew
}
Write-Pass "Source files" ($files.Count.ToString() + " file(s) ready in the unzipped folder")
Write-Pass "User files" ("kept existing Music and lyrics: " + $existingMusic.Count + " song file(s), " + $existingLyrics.Count + " lyric file(s); nothing in them is overwritten")

$sourceDll = Join-Path $payload "LiftoffLyrics.dll"
$sourceVersion = Get-FileVersionText $sourceDll
$sourceAppVersion = Get-FileVersionText (Join-Path $payload "LiftoffLyricsControl.exe")
if ((Get-NormalizedVersion $sourceVersion) -ne (Get-NormalizedVersion $sourceAppVersion)) {
    Stop-Fail "Source files" ("package version mismatch: DLL " + $sourceVersion + " vs control app " + $sourceAppVersion + ". Unzip the whole release zip again; nothing was changed.")
}
Write-Host ("Liftoff Lyrics " + $sourceVersion + " - install")

# 4. Work out which folders and files are new, then save anything that will be replaced.
$missingDirs = New-Object 'System.Collections.Generic.List[string]'
$missingSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$gameFull = [System.IO.Path]::GetFullPath($gameRoot).TrimEnd('\', '/')
foreach ($entry in $files) {
    $dest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $entry.Relative) $entry.Label
    $parent = Split-Path -Parent $dest
    while (-not [string]::IsNullOrEmpty($parent)) {
        $parentFull = [System.IO.Path]::GetFullPath($parent).TrimEnd('\', '/')
        if ([string]::Equals($parentFull, $gameFull, [System.StringComparison]::OrdinalIgnoreCase)) { break }
        if (Test-Path -LiteralPath $parent -PathType Container) { break }
        $relDir = Get-RelativePath $gameRoot $parent
        if ($missingSet.Add($relDir)) { $missingDirs.Add($relDir) }
        $parent = Split-Path -Parent $parent
    }
}
# 1.156.15: the two user folders are made only when they are missing.
foreach ($userRel in @($musicRel, $lyricsRel)) {
    $userDest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $userRel) ("user folder " + $userRel)
    if (-not (Test-Path -LiteralPath $userDest -PathType Container)) {
        $relDir = Get-RelativePath $gameRoot $userDest
        if ($missingSet.Add($relDir)) { $missingDirs.Add($relDir) }
    }
}

$bepDir = Join-Path $gameRoot "BepInEx"
$pluginDir = Join-Path $gameRoot $pluginRel
$stamp = Get-Date
$suffix = 1
$backupName = Get-BackupFolderName -When $stamp -Suffix $suffix
$backupDir = Assert-InsideGame $gameRoot (Join-Path $bepDir $backupName) "backup folder"
while (Test-Path -LiteralPath $backupDir) {
    $suffix++
    $backupName = Get-BackupFolderName -When $stamp -Suffix $suffix
    $backupDir = Assert-InsideGame $gameRoot (Join-Path $bepDir $backupName) "backup folder"
}

$legacyRoot = Join-Path $bepDir "plugins"
$legacyNames = @("LiftoffLyrics.dll", "SourceCheck.exe", "LiftoffLyricsControl.exe", "MediaWatcher.ps1", "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt")
$legacyPaths = New-Object 'System.Collections.Generic.List[string]'
foreach ($legacyName in $legacyNames) {
    $legacyPath = Join-Path $legacyRoot $legacyName
    if (Test-Path -LiteralPath $legacyPath -PathType Leaf) { $legacyPaths.Add($legacyPath) }
}

# 1.119.0: old shader bundles, old shader folders and stale docs from earlier versions
# are backed up and removed too, so they cannot load twice or confuse the player.
$legacyShaderFiles = @(
    (Join-Path $legacyRoot "LiftoffLyricsShaders.bundle"),
    (Join-Path $legacyRoot "LiftoffLyricsShaders.bundle.manifest"),
    (Join-Path $pluginDir "LiftoffLyricsShaders.bundle"),
    (Join-Path $pluginDir "LiftoffLyricsShaders.bundle.manifest"))
foreach ($legacyShaderFile in $legacyShaderFiles) {
    if (Test-Path -LiteralPath $legacyShaderFile -PathType Leaf) { $legacyPaths.Add($legacyShaderFile) }
}
$legacyFolders = @(
    (Join-Path $pluginDir "shader"),
    (Join-Path $pluginDir "shaders"),
    (Join-Path $pluginDir "LiftoffLyricsShaders"),
    (Join-Path $legacyRoot "LiftoffLyricsShaders"))
foreach ($legacyFolder in $legacyFolders) {
    if (-not (Test-Path -LiteralPath $legacyFolder -PathType Container)) { continue }
    foreach ($legacyChild in @(Get-ChildItem -LiteralPath $legacyFolder -Recurse -File -ErrorAction SilentlyContinue)) {
        if ($legacyChild -ne $null) { $legacyPaths.Add($legacyChild.FullName) }
    }
}
# 1.156.43: files from older releases that are not in the current release (old helpers,
# old DLLs or EXEs, temp or partial files, a leftover sync script) must not stay loadable.
# They are backed up and removed. User files and folders are protected above.
if (Test-Path -LiteralPath $pluginDir -PathType Container) {
    foreach ($oldFile in @(Get-ChildItem -LiteralPath $pluginDir -File -ErrorAction SilentlyContinue)) {
        if ($oldFile -eq $null) { continue }
        $oldRel = Get-RelativePath $gameRoot $oldFile.FullName
        if ($seenRel.Contains($oldRel) -or (Test-ProtectedRelativePath $oldRel)) { continue }
        $oldExt = $oldFile.Extension.ToLowerInvariant()
        $oldStale = ($oldFile.Name -match '(?i)^sync') -or
                    ($oldExt -in ".dll", ".exe", ".ps1", ".bat", ".cmd", ".bundle", ".manifest",
                        ".tmp", ".temp", ".partial", ".part", ".new", ".old", ".yml", ".yaml") -or
                    ($oldFile.Name -match '(?i)\.(tmp|temp|partial|part|new|old)$')
        if ($oldStale -and -not ($legacyPaths -contains $oldFile.FullName)) {
            $legacyPaths.Add($oldFile.FullName)
        }
    }
}
$installedDocsDir = Join-Path $gameRoot $docsRel
if (Test-Path -LiteralPath $installedDocsDir -PathType Container) {
    foreach ($oldDoc in @(Get-ChildItem -LiteralPath $installedDocsDir -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object { $_.Extension -in ".md", ".txt" })) {
        $oldDocRel = Get-RelativePath $gameRoot $oldDoc.FullName
        if (-not $seenRel.Contains($oldDocRel) -and -not (Test-ProtectedRelativePath $oldDocRel)) {
            $legacyPaths.Add($oldDoc.FullName)
        }
    }
}

$manifestLines = New-Object 'System.Collections.Generic.List[string]'
$manifestLines.Add("LiftoffLyrics-backup-v1")
foreach ($relDir in $missingDirs) {
    $manifestLines.Add("dir|" + $relDir)
}

$backedUp = 0
$newFiles = 0
$fullBackupCopied = $false
$legacyRemoved = 0
try {
    $script:targetForMessage = $backupDir
    New-DirectorySafe $backupDir
    if (Test-Path -LiteralPath $pluginDir -PathType Container) {
        $fullBackup = Join-Path $backupDir "plugin"
        $script:targetForMessage = $fullBackup
        Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force
        $fullBackupCopied = $true
    }
    foreach ($entry in $files) {
        $dest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $entry.Relative) $entry.Label
        if (Test-Path -LiteralPath $dest -PathType Leaf) {
            $backupFile = Join-Path (Join-Path $backupDir "files") $entry.Relative
            $backupParent = Split-Path -Parent $backupFile
            if (-not [string]::IsNullOrEmpty($backupParent)) {
                $script:targetForMessage = $backupParent
                New-DirectorySafe $backupParent
            }
            $script:targetForMessage = $backupFile
            Copy-Item -LiteralPath $dest -Destination $backupFile -Force
            $manifestLines.Add("file|" + $entry.Relative + "|" + $entry.Relative)
            $backedUp++
        }
        else {
            $manifestLines.Add("new|" + $entry.Relative)
            $newFiles++
        }
    }
    foreach ($legacyPath in $legacyPaths) {
        $legacyRel = Get-RelativePath $gameRoot $legacyPath
        $backupFile = Join-Path (Join-Path $backupDir "files") $legacyRel
        $backupParent = Split-Path -Parent $backupFile
        if (-not [string]::IsNullOrEmpty($backupParent)) {
            $script:targetForMessage = $backupParent
            New-DirectorySafe $backupParent
        }
        $script:targetForMessage = $backupFile
        Copy-Item -LiteralPath $legacyPath -Destination $backupFile -Force
        # Legacy leftovers are backed up here but removed on uninstall, not restored.
        $manifestLines.Add("new|" + $legacyRel)
        $backedUp++
    }

    $manifestPath = Join-Path $backupDir "manifest.txt"
    $script:targetForMessage = $manifestPath
    [System.IO.File]::WriteAllLines($manifestPath, $manifestLines.ToArray(), (New-Object System.Text.UTF8Encoding($false)))
}
catch {
    $backupError = $_.Exception
    try {
        if (Test-Path -LiteralPath $backupDir -PathType Container) {
            Remove-Item -LiteralPath $backupDir -Recurse -Force
        }
    }
    catch {
    }
    if (Test-PermissionError $backupError) { Stop-FailPermission }
    Stop-Fail "Backup" $backupError.Message
}
$backupSummary = (Get-RelativePath $gameRoot $backupDir) + " (" + $backedUp + " file(s) saved, " + $newFiles + " new file(s) recorded"
if ($fullBackupCopied) { $backupSummary = $backupSummary + ", full plugin folder copy" }
$backupSummary = $backupSummary + ")"
Write-Pass "Backup" $backupSummary

# Before removing or replacing anything, check every target folder can be written and
# every existing target file can be opened for write. A read-only folder or a locked
# file then stops the install before any mod file changes, not halfway through.
$probePaths = New-Object 'System.Collections.Generic.List[string]'
$probeDirs = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$preflightError = $null
$preflightTarget = $gameRoot
try {
    foreach ($entry in $files) {
        $dest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $entry.Relative) $entry.Label
        $script:targetForMessage = $dest
        $parent = Split-Path -Parent $dest
        if (-not [string]::IsNullOrEmpty($parent)) {
            $script:targetForMessage = $parent
            New-DirectorySafe $parent
            if ($probeDirs.Add($parent)) {
                $probe = Join-Path $parent (".liftoff-write-test-" + [guid]::NewGuid().ToString("N"))
                $probePaths.Add($probe)
                [System.IO.File]::WriteAllText($probe, "")
                [System.IO.File]::Delete($probe)
            }
        }
        if ([System.IO.File]::Exists($dest)) {
            $script:targetForMessage = $dest
            try { (Get-Item -LiteralPath $dest -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
            $probeStream = [System.IO.File]::Open($dest, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
            $probeStream.Dispose()
        }
    }
    foreach ($relDir in $missingDirs) {
        $dirFull = Assert-InsideGame $gameRoot (Join-Path $gameRoot $relDir) ("folder " + $relDir)
        if (-not (Test-Path -LiteralPath $dirFull -PathType Container)) {
            $script:targetForMessage = $dirFull
            New-DirectorySafe $dirFull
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
    # Leave the folder usable: remove the backup and empty folders made only for this failed try.
    try {
        if (Test-Path -LiteralPath $backupDir -PathType Container) { Remove-Item -LiteralPath $backupDir -Recurse -Force }
    }
    catch {
    }
    foreach ($relDir in @($missingDirs | Sort-Object { $_.Length } -Descending)) {
        try {
            $dirFull = Join-Path $gameRoot $relDir
            if ((Test-Path -LiteralPath $dirFull -PathType Container) -and
                @(Get-ChildItem -LiteralPath $dirFull -Force -ErrorAction SilentlyContinue).Count -eq 0) {
                Remove-Item -LiteralPath $dirFull -Force
            }
        }
        catch {
        }
    }
    $script:targetForMessage = $preflightTarget
    if (Test-PermissionError $preflightError) { Stop-FailPermission }
    Stop-Fail "Write check" ("Cannot replace " + $preflightTarget + " in the game folder: " + $preflightError.Message + " Close the game and LiftoffLyricsControl.exe, then try again. No files were replaced.")
}

# 5. Remove old root leftovers and stale files after they are safely in the backup,
# then copy the new files.
try {
    foreach ($legacyPath in $legacyPaths) {
        if (Test-Path -LiteralPath $legacyPath -PathType Leaf) {
            $script:targetForMessage = $legacyPath
            Remove-Item -LiteralPath $legacyPath -Force
            $legacyRemoved++
        }
    }
    foreach ($legacyFolder in $legacyFolders) {
        if (Test-Path -LiteralPath $legacyFolder -PathType Container) {
            $left = @(Get-ChildItem -LiteralPath $legacyFolder -Recurse -File -ErrorAction SilentlyContinue)
            if ($left.Count -eq 0) {
                $script:targetForMessage = $legacyFolder
                Remove-Item -LiteralPath $legacyFolder -Recurse -Force
            }
        }
    }
}
catch {
    if (Test-PermissionError $_.Exception) { Stop-FailPermission }
    Stop-Fail "Old leftovers" $_.Exception.Message
}

try {
    foreach ($entry in $files) {
        $dest = Assert-InsideGame $gameRoot (Join-Path $gameRoot $entry.Relative) $entry.Label
        $script:targetForMessage = $dest
        if (Test-ProtectedRelativePath $entry.Relative) {
            if (-not $entry.AllowNew) {
                Stop-Fail "Protected file" ("refusing to write " + $entry.Relative)
            }
            if (Test-Path -LiteralPath $dest) {
                Stop-Fail "Protected file" ("refusing to overwrite " + $entry.Relative)
            }
        }
        $parent = Split-Path -Parent $dest
        if (-not [string]::IsNullOrEmpty($parent)) {
            New-DirectorySafe $parent
        }
        $sourceFull = [System.IO.Path]::GetFullPath($entry.Source)
        if (-not [string]::Equals($sourceFull, $dest, [System.StringComparison]::OrdinalIgnoreCase)) {
            $temp = $dest + ".new"
            try {
                if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) }
                [System.IO.File]::Copy($entry.Source, $temp, $true)
                if ([System.IO.File]::Exists($dest)) {
                    try { (Get-Item -LiteralPath $dest -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
                    try {
                        [System.IO.File]::Replace($temp, $dest, $null)
                    } catch {
                        try { (Get-Item -LiteralPath $dest -Force).Attributes = [System.IO.FileAttributes]::Normal } catch { }
                        [System.IO.File]::Delete($dest)
                        [System.IO.File]::Move($temp, $dest)
                    }
                } else {
                    [System.IO.File]::Move($temp, $dest)
                }
            }
            catch {
                try { if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) } } catch { }
                throw
            }
        }
    }
}
catch {
    if (Test-PermissionError $_.Exception) { Stop-FailPermission }
    Stop-Fail "Install files" $_.Exception.Message
}
Write-Pass "Install files" ($files.Count.ToString() + " file(s) copied into BepInEx\plugins\LiftoffLyrics")

# 6. Read every written file back and compare its hash and version with the source file.
$bad = 0
foreach ($entry in $files) {
    $dest = Join-Path $gameRoot $entry.Relative
    if (-not (Test-Path -LiteralPath $dest -PathType Leaf)) { $bad++; continue }
    if ((Get-Sha256 $entry.Source) -ne (Get-Sha256 $dest)) { $bad++ }
}
if ($bad -gt 0) {
    Stop-Fail "Verify" ($bad.ToString() + " installed file(s) did not match the zip. Run UNINSTALL.bat to put the backup back.")
}
$installedVersion = Get-FileVersionText (Join-Path $gameRoot (Join-Path $pluginRel "LiftoffLyrics.dll"))
$installedAppVersion = Get-FileVersionText (Join-Path $gameRoot (Join-Path $pluginRel "LiftoffLyricsControl.exe"))
if ((Get-NormalizedVersion $installedVersion) -ne (Get-NormalizedVersion $sourceVersion) -or (Get-NormalizedVersion $installedAppVersion) -ne (Get-NormalizedVersion $sourceAppVersion)) {
    Stop-Fail "Verify" ("version mismatch: DLL " + $installedVersion + " vs " + $sourceVersion + ", app " + $installedAppVersion + " vs " + $sourceAppVersion)
}
Write-Pass "Verify" ("LiftoffLyrics " + $installedVersion + "; " + $files.Count + " installed file(s) match the zip; DLL and app versions match " + $sourceVersion)
$copiedLabels = @($files | ForEach-Object { $_.Label })
Write-Pass "Files copied" ($files.Count.ToString() + " file(s): " + ($copiedLabels -join ", "))
$backupDetail = Get-RelativePath $gameRoot $backupDir
if ($fullBackupCopied) { $backupDetail = $backupDetail + " (full plugin folder copy)" } else { $backupDetail = $backupDetail + " (manifest only; no old plugin folder)" }
Write-Pass "Backup folder" $backupDetail
Write-Pass "Kept folders" "Music, lyrics, LyricOffsets.txt, Songs.txt, logs, control, BepInEx\config"
# 1.156.39: keep the newest 5 backup folders. The backup made by this run is always
# kept, even if the clock moved back and its date looks older.
try {
    $backupKeepCount = 5
    $allBackupDirs = @(Get-ChildItem -LiteralPath $bepDir -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like "LiftoffLyrics-backup-*" -and (Get-BackupSortKey $_.Name) -gt 0 })
    $keptBackupNames = New-Object 'System.Collections.Generic.List[string]'
    $keptBackupNames.Add($backupName)
    $sortedBackups = @($allBackupDirs | Sort-Object @{ Expression = { Get-BackupSortKey $_.Name }; Descending = $true }, Name)
    foreach ($candidate in $sortedBackups) {
        if ($keptBackupNames.Count -ge $backupKeepCount) { break }
        if (-not $keptBackupNames.Contains($candidate.Name)) { $keptBackupNames.Add($candidate.Name) }
    }
    $removedBackups = 0
    foreach ($candidate in $sortedBackups) {
        if ($keptBackupNames.Contains($candidate.Name)) { continue }
        try {
            Remove-Item -LiteralPath $candidate.FullName -Recurse -Force
            $removedBackups++
        }
        catch {
        }
    }
    if ($removedBackups -gt 0) {
        Write-Pass "Old backups" ("removed " + $removedBackups + " older backup(s); newest " + $backupKeepCount + " backup folders are kept")
    }
    else {
        Write-Pass "Old backups" ("none to remove; newest " + $backupKeepCount + " backup folders are kept")
    }
}
catch {
    Write-Pass "Old backups" "none removed; newest 5 backup folders are kept"
}
if ($legacyRemoved -gt 0) { Write-Pass "Old leftovers" ($legacyRemoved.ToString() + " old file(s) moved to backup") }
Write-Pass "Done" ("Liftoff Lyrics " + $installedVersion + " installed in " + $gameRoot)
Write-Host "Next: start Liftoff Micro Drones and play a song. Double-click LiftoffLyricsControl.exe to open the desktop control app."
Write-Host ("To remove it later: double-click UNINSTALL.bat in the same folder.")
exit 0
