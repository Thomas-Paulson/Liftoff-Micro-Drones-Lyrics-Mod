# Tests the one-click installer and uninstaller on a fake game folder with spaces.
# No real game files are touched. Run with:
#   pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-setup.ps1

param([switch]$Keep)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($repo)) { $repo = (Get-Location).Path }
$psExe = (Get-Process -Id $PID).Path
$work = Join-Path ([System.IO.Path]::GetTempPath()) ("liftoff-setup-test-" + [Guid]::NewGuid().ToString("N"))
$script:passed = 0
$script:failed = 0
$script:failures = New-Object 'System.Collections.Generic.List[string]'

function Check {
    param([bool]$Condition, [string]$Name, [string]$Detail = "")
    if ($Condition) {
        $script:passed++
        Write-Host ("PASS  " + $Name) -ForegroundColor Green
    }
    else {
        $script:failed++
        $script:failures.Add($Name + ": " + $Detail)
        Write-Host ("FAIL  " + $Name + ": " + $Detail) -ForegroundColor Red
    }
}

function Has-Text {
    param([string]$Text, [string]$Needle)
    if ($null -eq $Text) { return $false }
    return $Text.IndexOf($Needle, [System.StringComparison]::OrdinalIgnoreCase) -ge 0
}

function Write-TextFile {
    param([string]$Path, [string]$Text)
    $parent = Split-Path -Parent $Path
    if (-not [string]::IsNullOrEmpty($parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    [System.IO.File]::WriteAllText($Path, $Text)
}

function Get-Sha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Get-TreeSnapshot {
    param([string]$Root)
    $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $dirs = @(Get-ChildItem -LiteralPath $rootFull -Recurse -Directory -Force |
        ForEach-Object { $_.FullName.Substring($rootFull.Length + 1).Replace('\', '/') } | Sort-Object)
    foreach ($dir in $dirs) { $lines.Add("D|" + $dir) }
    $files = @(Get-ChildItem -LiteralPath $rootFull -Recurse -File -Force |
        ForEach-Object {
            $rel = $_.FullName.Substring($rootFull.Length + 1).Replace('\', '/')
            "F|" + $rel + "|" + (Get-Sha256 $_.FullName)
        } | Sort-Object)
    foreach ($file in $files) { $lines.Add($file) }
    return ($lines -join "`n")
}

function Get-WithoutBackups {
    param([string]$Snapshot)
    return ((@($Snapshot -split "`n") | Where-Object { $_ -notmatch 'LiftoffLyrics-backup-' }) -join "`n")
}

function Get-WithoutKeptUserFolders {
    param([string]$Snapshot)
    return ((@($Snapshot -split "`n") | Where-Object {
        $_ -ne 'D|BepInEx/plugins/LiftoffLyrics/Music' -and $_ -ne 'D|BepInEx/plugins/LiftoffLyrics/lyrics'
    }) -join "`n")
}

function Get-BackupDirs {
    param([string]$GameRoot)
    $bepDir = Join-Path $GameRoot "BepInEx"
    if (-not (Test-Path -LiteralPath $bepDir -PathType Container)) { return @() }
    return @(Get-ChildItem -LiteralPath $bepDir -Directory -Filter "LiftoffLyrics-backup-*" -ErrorAction SilentlyContinue | Sort-Object Name)
}

function Invoke-SetupScript {
    param([string]$ScriptPath, [string[]]$ScriptArgs = @())
    $old = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $out = (& $psExe -NoProfile -ExecutionPolicy Bypass -File $ScriptPath @ScriptArgs 2>&1 | Out-String)
    $code = $LASTEXITCODE
    $ErrorActionPreference = $old
    return @{ ExitCode = $code; Output = $out }
}

function Copy-Required {
    param([string]$Source, [string]$Destination)
    if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
        throw ("Missing test input: " + $Source)
    }
    $parent = Split-Path -Parent $Destination
    if (-not [string]::IsNullOrEmpty($parent)) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    Copy-Item -LiteralPath $Source -Destination $Destination -Force
}

function Copy-Release {
    param([string]$From, [string]$To)
    Copy-Item -LiteralPath $From -Destination $To -Recurse -Force
}

try {
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    Write-Host ("Working folder: " + $work)

    # ---------- Static checks on the files in the zip root ----------
    $startHerePath = Join-Path $repo "START-HERE.txt"
    $startHereLines = @(Get-Content -LiteralPath $startHerePath -Encoding UTF8)
    Check ($startHereLines.Count -eq 7) "START-HERE.txt has exactly seven lines" ("got " + $startHereLines.Count)
    if ($startHereLines.Count -eq 7) {
        Check (Has-Text $startHereLines[0] "INSTALL.bat") "START-HERE line 1 says INSTALL.bat" $startHereLines[0]
        Check (Has-Text $startHereLines[1] "start") "START-HERE line 2 says start the game" $startHereLines[1]
        Check (Has-Text $startHereLines[2] "30 seconds") "START-HERE line 3 says 30 seconds" $startHereLines[2]
        Check (Has-Text $startHereLines[3] "F7") "START-HERE line 4 says F7" $startHereLines[3]
        Check (Has-Text $startHereLines[4] "quit") "START-HERE line 5 says quit" $startHereLines[4]
        Check (Has-Text $startHereLines[5] "Collect.bat") "START-HERE line 6 says Collect.bat" $startHereLines[5]
        Check (Has-Text $startHereLines[6] "send-me.zip") "START-HERE line 7 says send-me.zip" $startHereLines[6]
    }

    $installBat = Get-Content -LiteralPath (Join-Path $repo "INSTALL.bat") -Raw
    $uninstallBat = Get-Content -LiteralPath (Join-Path $repo "UNINSTALL.bat") -Raw
    Check (Has-Text $installBat "-NoProfile -ExecutionPolicy Bypass -File") "INSTALL.bat uses -NoProfile -ExecutionPolicy Bypass -File" ""
    Check (Has-Text $uninstallBat "-NoProfile -ExecutionPolicy Bypass -File") "UNINSTALL.bat uses -NoProfile -ExecutionPolicy Bypass -File" ""
    Check (Has-Text $installBat '%~dp0Install.ps1') "INSTALL.bat calls Install.ps1 next to itself" ""
    Check (Has-Text $uninstallBat '%~dp0Uninstall.ps1') "UNINSTALL.bat calls Uninstall.ps1 next to itself" ""
    Check ((Has-Text $installBat '-GameDir "%~1"') -and (Has-Text $uninstallBat '-GameDir "%~1"')) "both BAT files accept a dragged folder" ""
    Check ((Has-Text $installBat "pause") -and (Has-Text $uninstallBat "pause")) "both BAT files keep the window open" ""
    Check (($installBat -match "`r`n") -and ($uninstallBat -match "`r`n")) "BAT files use CRLF line endings" ""

    $collectBat = Get-Content -LiteralPath (Join-Path $repo "Collect.bat") -Raw
    Check (Has-Text $collectBat "-NoProfile -ExecutionPolicy Bypass -File") "Collect.bat uses -NoProfile -ExecutionPolicy Bypass -File" ""
    Check (Has-Text $collectBat '%~dp0Collect.ps1') "Collect.bat calls Collect.ps1 next to itself" ""
    Check (Has-Text $collectBat '-GameRoot "%~1"') "Collect.bat accepts a dragged game folder" ""
    Check (Has-Text $collectBat "pause") "Collect.bat keeps the window open" ""
    Check ($collectBat -match "`r`n") "Collect.bat uses CRLF line endings" ""

    # ---------- Stage a release folder from the repo ----------
    $release = Join-Path $work "Liftoff Lyrics 1.44.0"
    New-Item -ItemType Directory -Force -Path $release | Out-Null
    $rootFiles = @("INSTALL.bat", "UNINSTALL.bat", "Install.ps1", "Uninstall.ps1", "FindGame.ps1",
        "START-HERE.txt", "README.md", "USAGE.md", "SETTINGS.md", "QUICKSTART.md", "TEST-SHEET.md", "REPORT.md",
        "Collect.bat", "Collect.ps1", "Verify.bat", "Verify.ps1")
    foreach ($name in $rootFiles) {
        Copy-Required (Join-Path $repo $name) (Join-Path $release $name)
    }
    $docsSource = Join-Path $repo "docs"
    $docsTarget = Join-Path $release "docs"
    New-Item -ItemType Directory -Force -Path $docsTarget | Out-Null
    foreach ($doc in @(Get-ChildItem -LiteralPath $docsSource -File -Filter "*.md" | Sort-Object Name)) {
        Copy-Required $doc.FullName (Join-Path $docsTarget $doc.Name)
    }
    $payloadSource = Join-Path $repo "src/LiftoffLyrics/bin/Release/netstandard2.1/LiftoffLyrics.dll"
    $sourceCheck = Join-Path $repo "tools/SourceCheck/bin/Release/net472/SourceCheck.exe"
    $payloadTarget = Join-Path $release (Join-Path "BepInEx" (Join-Path "plugins" "LiftoffLyrics"))
    $payloadDocTarget = Join-Path $payloadTarget "docs"
    $releaseSample = Join-Path $release (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "lyrics" "example.lrc"))))
    if (-not (Test-Path -LiteralPath $payloadTarget -PathType Container)) { New-Item -ItemType Directory -Force -Path $payloadTarget | Out-Null }
    Copy-Required $payloadSource (Join-Path $payloadTarget "LiftoffLyrics.dll")
    Copy-Required (Join-Path $repo "src/LiftoffLyrics/MediaWatcher.ps1") (Join-Path $payloadTarget "MediaWatcher.ps1")
    Copy-Required (Join-Path $repo "tools/fonts/ArchivoBlack-Regular.ttf") (Join-Path $payloadTarget "ArchivoBlack-Regular.ttf")
    Copy-Required (Join-Path $repo "src/LiftoffLyrics/NeonGlyphs.txt") (Join-Path $payloadTarget "NeonGlyphs.txt")
    Copy-Required $sourceCheck (Join-Path $payloadTarget "SourceCheck.exe")
    Copy-Required (Join-Path $repo "samples/example.lrc") $releaseSample
    # The release root holds docs\*.md; the installer copies them into the game's docs folder.
    if (Test-Path -LiteralPath $payloadDocTarget -PathType Container) {
        Remove-Item -LiteralPath $payloadDocTarget -Recurse -Force
    }

    $payloadDllHash = Get-Sha256 $payloadSource
    $releaseReadmeHash = Get-Sha256 (Join-Path $release "README.md")
    $releaseSampleHash = Get-Sha256 $releaseSample

    # ---------- Collect.bat/Collect.ps1 packs all seven kinds of file in one send-me.zip ----------
    $collectGame = Join-Path $work "Collect Game Folder"
    $collectOut = Join-Path $work "Collect Out"
    Write-TextFile (Join-Path $collectGame "winhttp.dll") "stub winhttp"
    Write-TextFile (Join-Path $collectGame "Liftoff Micro Drones.exe") "stub game exe"
    Write-TextFile (Join-Path $collectGame (Join-Path "BepInEx" (Join-Path "core" "BepInEx.dll"))) "stub bepinex"
    Write-TextFile (Join-Path $collectGame (Join-Path "BepInEx" "LogOutput.log")) "LOG MARKER: BepInEx log"
    Write-TextFile (Join-Path $collectGame (Join-Path "BepInEx" (Join-Path "config" "com.freebuff.liftofflyrics.cfg"))) "[General]`r`nCONFIG MARKER`r`n"
    Write-TextFile (Join-Path $collectGame "liftofflyrics-report.txt") "REPORT MARKER: F7 report"
    Write-TextFile (Join-Path $collectGame "liftofflyrics-state.json") "{`"schema`":`"liftofflyrics-state-v1`",`"songTitle`":`"Collect Marker`"}"
    Write-TextFile (Join-Path $collectGame "liftofflyrics-proof.txt") "PROOF MARKER: nine lines`r`nPASS  plugin loaded: Liftoff Lyrics 1.44.0"
    $collectDll = Join-Path $collectGame (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll")))
    Write-TextFile $collectDll "collect plugin dll bytes"
    $collectDllHash = Get-Sha256 $collectDll
    Write-TextFile (Join-Path $collectGame (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "lyrics" "Artist - Song.lrc"))))) "[00:01.00]LRC MARKER one"
    Write-TextFile (Join-Path $collectGame (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "lyrics" (Join-Path "sub" "Nested - Song.lrc")))))) "[00:02.00]LRC MARKER nested"

    $collectRun = Invoke-SetupScript (Join-Path $release "Collect.ps1") @("-GameRoot", $collectGame, "-Desktop", $collectOut)
    Check ($collectRun.ExitCode -eq 0) "Collect.ps1 exits 0" ("exit " + $collectRun.ExitCode + " output: " + $collectRun.Output)
    $collectZip = Join-Path $collectOut "send-me.zip"
    Check (Test-Path -LiteralPath $collectZip -PathType Leaf) "Collect.ps1 writes send-me.zip to the Desktop" $collectRun.Output
    $collectEntries = @()
    $collectTexts = @{}
    if (Test-Path -LiteralPath $collectZip -PathType Leaf) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
        $zipArchive = [System.IO.Compression.ZipFile]::OpenRead($collectZip)
        try {
            foreach ($entry in $zipArchive.Entries) {
                $name = $entry.FullName.Replace('\', '/')
                $collectEntries += $name
                if (-not $name.EndsWith('/')) {
                    $reader = New-Object System.IO.StreamReader($entry.Open())
                    try { $collectTexts[$name] = $reader.ReadToEnd() } finally { $reader.Dispose() }
                }
            }
        }
        finally {
            $zipArchive.Dispose()
        }
    }

    Check ($collectEntries -contains "BepInEx/LogOutput.log") "send-me.zip has the BepInEx log" ($collectEntries -join ", ")
    Check ($collectEntries -contains "liftofflyrics-report.txt") "send-me.zip has liftofflyrics-report.txt" ($collectEntries -join ", ")
    Check ($collectEntries -contains "liftofflyrics-state.json") "send-me.zip has liftofflyrics-state.json" ($collectEntries -join ", ")
    Check ($collectEntries -contains "liftofflyrics-proof.txt") "send-me.zip has liftofflyrics-proof.txt" ($collectEntries -join ", ")
    Check ($collectEntries -contains "BepInEx/config/com.freebuff.liftofflyrics.cfg") "send-me.zip has the config file" ($collectEntries -join ", ")
    Check ($collectEntries -contains "machine.txt") "send-me.zip has machine.txt" ($collectEntries -join ", ")
    Check (($collectEntries -contains "lyrics/Artist - Song.lrc") -and ($collectEntries -contains "lyrics/sub/Nested - Song.lrc")) "send-me.zip has every cached .lrc file, including a nested one" ($collectEntries -join ", ")
    Check (($collectTexts["BepInEx/LogOutput.log"] -match "LOG MARKER") -and
           ($collectTexts["liftofflyrics-report.txt"] -match "REPORT MARKER") -and
           ($collectTexts["liftofflyrics-proof.txt"] -match "PROOF MARKER") -and
           ($collectTexts["BepInEx/config/com.freebuff.liftofflyrics.cfg"] -match "CONFIG MARKER") -and
           ($collectTexts["lyrics/Artist - Song.lrc"] -match "LRC MARKER one") -and
           ($collectTexts["lyrics/sub/Nested - Song.lrc"] -match "LRC MARKER nested")) "send-me.zip copies the contents of the log, report, config and both .lrc files" ""
    $stateEntryText = [string]$collectTexts["liftofflyrics-state.json"]
    Check (Has-Text $stateEntryText "Collect Marker") "send-me.zip copies the state JSON" $stateEntryText
    $machineText = [string]$collectTexts["machine.txt"]
    Check ((Has-Text $machineText "OS build:") -and (Has-Text $machineText "GPU:") -and
           (Has-Text $machineText "Game version:") -and (Has-Text $machineText "BepInEx version:") -and
           (Has-Text $machineText "Plugin DLL SHA-256:")) "machine.txt has OS build, GPU, game version, BepInEx version and plugin DLL hash" $machineText
    Check (Has-Text $machineText $collectDllHash) "machine.txt plugin DLL hash matches the installed DLL" $machineText
    Check ((Has-Text ([string]$collectTexts["missing.txt"]) "No files are missing")) "missing.txt says all seven kinds were found" ([string]$collectTexts["missing.txt"])

    # Collect.ps1 names liftofflyrics-proof.txt in missing.txt when the key was not pressed.
    $collectOutMissing = Join-Path $work "Collect Out Missing"
    Remove-Item -LiteralPath (Join-Path $collectGame "liftofflyrics-proof.txt") -Force
    $collectMissingRun = Invoke-SetupScript (Join-Path $release "Collect.ps1") @("-GameRoot", $collectGame, "-Desktop", $collectOutMissing)
    Check ($collectMissingRun.ExitCode -eq 0) "Collect.ps1 without the proof file exits 0" ("exit " + $collectMissingRun.ExitCode + " output: " + $collectMissingRun.Output)
    $missingEntries = @()
    $missingText = ""
    $missingZip = Join-Path $collectOutMissing "send-me.zip"
    if (Test-Path -LiteralPath $missingZip -PathType Leaf) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
        $missingArchive = [System.IO.Compression.ZipFile]::OpenRead($missingZip)
        try {
            foreach ($entry in $missingArchive.Entries) {
                $name = $entry.FullName.Replace('\', '/')
                $missingEntries += $name
                if ($name -eq "missing.txt") {
                    $reader = New-Object System.IO.StreamReader($entry.Open())
                    try { $missingText = $reader.ReadToEnd() } finally { $reader.Dispose() }
                }
            }
        }
        finally {
            $missingArchive.Dispose()
        }
    }
    Check ($missingEntries -notcontains "liftofflyrics-proof.txt") "send-me.zip without the proof file has no proof entry" ($missingEntries -join ", ")
    Check (Has-Text $missingText "liftofflyrics-proof.txt") "missing.txt names liftofflyrics-proof.txt when it is absent" $missingText

    # ---------- Build the fake game folder with spaces ----------
    $game = Join-Path $work (Join-Path "Games and Stuff" "Liftoff Micro Drones")
    $oldDllText = "OLD LiftoffLyrics.dll from before 1.44.0"
    $oldDocText = "OLD README in docs from before 1.44.0"
    Write-TextFile (Join-Path $game "winhttp.dll") "stub winhttp"
    Write-TextFile (Join-Path $game "Liftoff Micro Drones.exe") "stub game exe"
    Write-TextFile (Join-Path $game (Join-Path "BepInEx" (Join-Path "core" "BepInEx.dll"))) "stub BepInEx 5 core"
    $oldDll = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll")))
    $oldDoc = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "docs" "README.md"))))
    Write-TextFile $oldDll $oldDllText
    Write-TextFile $oldDoc $oldDocText
    Write-TextFile (Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "Other Mod" "Keep Me.dll")))) "other mod"
    Write-TextFile (Join-Path $game (Join-Path "BepInEx" (Join-Path "config" "LiftoffLyrics.cfg"))) "old config"
    Write-TextFile (Join-Path $game (Join-Path "Music" "song.ogg")) "music bytes"
    $oldDllHash = Get-Sha256 $oldDll
    $oldDocHash = Get-Sha256 $oldDoc
    $initialSnapshot = Get-TreeSnapshot $game

    $installScript = Join-Path $release "Install.ps1"
    $uninstallScript = Join-Path $release "Uninstall.ps1"
    $sampleInstalled = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "lyrics" "example.lrc"))))
    $installedDll = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll")))
    $installedDoc = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "docs" "README.md"))))

    # ---------- Round 1: install twice, then uninstall ----------
    $r1 = Invoke-SetupScript $installScript @("-GameDir", $game)
    Check ($r1.ExitCode -eq 0) "install 1 exits 0" ("exit " + $r1.ExitCode + " output: " + $r1.Output)
    Check (-not ($r1.Output -match '(?m)^FAIL')) "install 1 prints no FAIL" $r1.Output
    Check (Has-Text $r1.Output "PASS  Game folder") "install 1 prints PASS Game folder" $r1.Output
    Check (Has-Text $r1.Output "PASS  Backup") "install 1 prints PASS Backup" $r1.Output
    Check (Has-Text $r1.Output "PASS  Install files") "install 1 prints PASS Install files" $r1.Output
    Check (Has-Text $r1.Output "PASS  Verify") "install 1 prints PASS Verify" $r1.Output
    Check ((Test-Path -LiteralPath $installedDll -PathType Leaf) -and ((Get-Sha256 $installedDll) -eq $payloadDllHash)) "install 1 puts the plugin DLL in BepInEx\plugins\LiftoffLyrics" ""
    Check ((Test-Path -LiteralPath $installedDoc -PathType Leaf) -and ((Get-Sha256 $installedDoc) -eq $releaseReadmeHash)) "install 1 copies the docs to the right place" ""
    Check ((Test-Path -LiteralPath $sampleInstalled -PathType Leaf) -and ((Get-Sha256 $sampleInstalled) -eq $releaseSampleHash)) "install 1 copies the sample lyric into the empty lyrics folder" ""
    $b1 = @(Get-BackupDirs $game)
    Check ($b1.Count -eq 1) "install 1 makes one dated backup folder" ("got " + $b1.Count)
    if ($b1.Count -ge 1) {
        Check ($b1[0].Name -match '^LiftoffLyrics-backup-\d{8}-\d{6}(-\d+)?$') "backup folder is named LiftoffLyrics-backup-<date>" $b1[0].Name
        $bDll = Join-Path $b1[0].FullName (Join-Path "files" (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll"))))
        $bDoc = Join-Path $b1[0].FullName (Join-Path "files" (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "docs" "README.md")))))
        Check ((Test-Path -LiteralPath $bDll -PathType Leaf) -and ((Get-Sha256 $bDll) -eq $oldDllHash)) "install 1 backs up the replaced DLL" ""
        Check ((Test-Path -LiteralPath $bDoc -PathType Leaf) -and ((Get-Sha256 $bDoc) -eq $oldDocHash)) "install 1 backs up the replaced docs" ""
        Check (Test-Path -LiteralPath (Join-Path $b1[0].FullName "manifest.txt") -PathType Leaf) "install 1 writes a backup manifest" ""
    }
    $afterInstall1 = Get-TreeSnapshot $game
    $installedTree1 = Get-WithoutBackups $afterInstall1

    $r2 = Invoke-SetupScript $installScript @("-GameDir", $game)
    Check ($r2.ExitCode -eq 0) "install 2 exits 0" ("exit " + $r2.ExitCode + " output: " + $r2.Output)
    Check (-not ($r2.Output -match '(?m)^FAIL')) "install 2 prints no FAIL" $r2.Output
    $b2 = @(Get-BackupDirs $game)
    Check ($b2.Count -eq 2) "install 2 keeps both backup folders" ("got " + $b2.Count)
    $installedTree2 = Get-WithoutBackups (Get-TreeSnapshot $game)
    Check ($installedTree2 -eq $installedTree1) "install 2 leaves the installed files identical to install 1 (clean second install)" ""
    Check ((Get-Sha256 $installedDll) -eq $payloadDllHash) "install 2 still has the zip plugin DLL" ""
    $backupDllHashes = @()
    $backupDocHashes = @()
    foreach ($bd in $b2) {
        $p1 = Join-Path $bd.FullName (Join-Path "files" (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "LiftoffLyrics.dll"))))
        if (Test-Path -LiteralPath $p1 -PathType Leaf) { $backupDllHashes += (Get-Sha256 $p1) }
        $p2 = Join-Path $bd.FullName (Join-Path "files" (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" (Join-Path "docs" "README.md")))))
        if (Test-Path -LiteralPath $p2 -PathType Leaf) { $backupDocHashes += (Get-Sha256 $p2) }
    }
    Check (($backupDllHashes -contains $oldDllHash) -and ($backupDllHashes -contains $payloadDllHash)) "the two backups hold the old DLL and the first install's DLL" ($backupDllHashes -join ",")
    Check ($backupDocHashes -contains $oldDocHash) "a backup holds the old docs file" ($backupDocHashes -join ",")

    $u1 = Invoke-SetupScript $uninstallScript @("-GameDir", $game)
    Check ($u1.ExitCode -eq 0) "uninstall after two installs exits 0" ("exit " + $u1.ExitCode + " output: " + $u1.Output)
    Check (-not ($u1.Output -match '(?m)^FAIL')) "uninstall prints no FAIL" $u1.Output
    Check ((Has-Text $u1.Output "Removed") -and (Has-Text $u1.Output "Restored")) "uninstall says what it removed and restored" $u1.Output
    Check ($u1.Output -match 'Restored\s+.*LiftoffLyrics\.dll') "uninstall says it restored the old DLL" $u1.Output
    Check ($u1.Output -match 'Removed\s+.*LiftoffLyrics-backup-.*\(backup folder\)') "uninstall says it removed the backup folder" $u1.Output
    Check (@(Get-BackupDirs $game).Count -eq 0) "uninstall removes all backup folders" ""
    Check ((Test-Path -LiteralPath $installedDll -PathType Leaf) -and ((Get-Sha256 $installedDll) -eq $oldDllHash)) "the old DLL is back" ""
    Check ((Test-Path -LiteralPath $installedDoc -PathType Leaf) -and ((Get-Sha256 $installedDoc) -eq $oldDocHash)) "the old docs file is back" ""
    Check (-not (Test-Path -LiteralPath $sampleInstalled)) "the installer's sample lyric is removed" ""
    $afterUninstall1 = Get-TreeSnapshot $game
    $keptMusic = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "Music")))
    $keptLyrics = Join-Path $game (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "LiftoffLyrics" "lyrics")))
    Check ((Has-Text $u1.Output "Kept") -and (Has-Text $u1.Output "user folder")) "uninstall says it kept the user folders" $u1.Output
    Check (((Test-Path -LiteralPath $keptMusic -PathType Container) -and ((@(Get-ChildItem -LiteralPath $keptMusic -Force)).Count -eq 0)) -and
           ((Test-Path -LiteralPath $keptLyrics -PathType Container) -and ((@(Get-ChildItem -LiteralPath $keptLyrics -Force)).Count -eq 0))) "uninstall keeps the empty Music and lyrics folders for the user" ""
    Check ((Get-WithoutKeptUserFolders $afterUninstall1) -eq $initialSnapshot) "uninstall leaves the game folder exactly as it started (all hashes and other folders)" ""

    $beforeU1b = Get-TreeSnapshot $game
    $u1b = Invoke-SetupScript $uninstallScript @("-GameDir", $game)
    Check ($u1b.ExitCode -eq 0) "uninstall with no backup exits 0" ("exit " + $u1b.ExitCode + " output: " + $u1b.Output)
    Check ((Has-Text $u1b.Output "no Liftoff Lyrics backup found") -and ((Get-TreeSnapshot $game) -eq $beforeU1b)) "uninstall with no backup changes nothing" $u1b.Output

    # ---------- Round 2: install twice, then uninstall again ----------
    $r3 = Invoke-SetupScript $installScript @("-GameDir", $game)
    Check ($r3.ExitCode -eq 0) "second round install 1 exits 0" ("exit " + $r3.ExitCode + " output: " + $r3.Output)
    Check ((Get-WithoutBackups (Get-TreeSnapshot $game)) -eq $installedTree1) "second round install 1 matches the clean install" ""
    $r4 = Invoke-SetupScript $installScript @("-GameDir", $game)
    Check ($r4.ExitCode -eq 0) "second round install 2 exits 0" ("exit " + $r4.ExitCode + " output: " + $r4.Output)
    Check (@(Get-BackupDirs $game).Count -eq 2) "second round install 2 keeps both backup folders" ""
    Check ((Get-WithoutBackups (Get-TreeSnapshot $game)) -eq $installedTree1) "second round install 2 is clean too" ""
    $u2 = Invoke-SetupScript $uninstallScript @("-GameDir", $game)
    Check ($u2.ExitCode -eq 0) "second round uninstall exits 0" ("exit " + $u2.ExitCode + " output: " + $u2.Output)
    Check (@(Get-BackupDirs $game).Count -eq 0) "second round uninstall removes all backup folders" ""
    Check ((Get-WithoutKeptUserFolders (Get-TreeSnapshot $game)) -eq $initialSnapshot) "second round uninstall restores the exact original folder and keeps Music and lyrics" ""

    # ---------- Refuse broken game folders ----------
    $badWin = Join-Path $work (Join-Path "Bad Game No Winhttp" "Liftoff Micro Drones")
    Write-TextFile (Join-Path $badWin "Liftoff Micro Drones.exe") "stub game exe"
    Write-TextFile (Join-Path $badWin (Join-Path "BepInEx" (Join-Path "core" "BepInEx.dll"))) "stub core"
    $badWinBefore = Get-TreeSnapshot $badWin
    foreach ($pair in @(@{ Name = "install"; Script = $installScript }, @{ Name = "uninstall"; Script = $uninstallScript })) {
        $r = Invoke-SetupScript $pair.Script @("-GameDir", $badWin)
        $failLines = @($r.Output -split "`r?`n" | Where-Object { $_ -match '^FAIL' })
        Check ($r.ExitCode -ne 0) ($pair.Name + " refuses a game folder without winhttp.dll") ("exit " + $r.ExitCode)
        Check (($failLines.Count -eq 1) -and (Has-Text $r.Output "winhttp.dll is missing") -and (Has-Text $r.Output "Install BepInEx 5")) ($pair.Name + " says in one line that winhttp.dll is missing and to install BepInEx 5 first") $r.Output
        Check ((Get-TreeSnapshot $badWin) -eq $badWinBefore) ($pair.Name + " changes nothing when winhttp.dll is missing") ""
    }

    $badCore = Join-Path $work (Join-Path "Bad Game No Core" "Liftoff Micro Drones")
    Write-TextFile (Join-Path $badCore "winhttp.dll") "stub winhttp"
    Write-TextFile (Join-Path $badCore (Join-Path "BepInEx" (Join-Path "plugins" (Join-Path "Other" "keep.txt")))) "keep me"
    $badCoreBefore = Get-TreeSnapshot $badCore
    foreach ($pair in @(@{ Name = "install"; Script = $installScript }, @{ Name = "uninstall"; Script = $uninstallScript })) {
        $r = Invoke-SetupScript $pair.Script @("-GameDir", $badCore)
        $failLines = @($r.Output -split "`r?`n" | Where-Object { $_ -match '^FAIL' })
        Check ($r.ExitCode -ne 0) ($pair.Name + " refuses a game folder without BepInEx\core") ("exit " + $r.ExitCode)
        Check (($failLines.Count -eq 1) -and (Has-Text $r.Output "BepInEx\core is missing") -and (Has-Text $r.Output "Install BepInEx 5")) ($pair.Name + " says in one line that BepInEx\core is missing and to install BepInEx 5 first") $r.Output
        Check ((Get-TreeSnapshot $badCore) -eq $badCoreBefore) ($pair.Name + " changes nothing when BepInEx\core is missing") ""
    }

    $emptyCore = Join-Path $work (Join-Path "Bad Game Empty Core" "Liftoff Micro Drones")
    Write-TextFile (Join-Path $emptyCore "winhttp.dll") "stub winhttp"
    New-Item -ItemType Directory -Force -Path (Join-Path $emptyCore (Join-Path "BepInEx" "core")) | Out-Null
    $emptyCoreBefore = Get-TreeSnapshot $emptyCore
    foreach ($pair in @(@{ Name = "install"; Script = $installScript }, @{ Name = "uninstall"; Script = $uninstallScript })) {
        $r = Invoke-SetupScript $pair.Script @("-GameDir", $emptyCore)
        $failLines = @($r.Output -split "`r?`n" | Where-Object { $_ -match '^FAIL' })
        Check ($r.ExitCode -ne 0) ($pair.Name + " refuses an empty BepInEx\core folder") ("exit " + $r.ExitCode)
        Check (($failLines.Count -eq 1) -and (Has-Text $r.Output "BepInEx\core is missing") -and (Has-Text $r.Output "BepInEx.dll") -and (Has-Text $r.Output "Install BepInEx 5")) ($pair.Name + " says in one line that BepInEx.dll is missing and to install BepInEx 5 first") $r.Output
        Check ((Get-TreeSnapshot $emptyCore) -eq $emptyCoreBefore) ($pair.Name + " changes nothing when BepInEx\core is empty") ""
    }

    # ---------- Find the game from the folder the installer sits in ----------
    $autoGame = Join-Path $work (Join-Path "Auto Found Game" "Liftoff Micro Drones")
    Write-TextFile (Join-Path $autoGame "winhttp.dll") "stub winhttp"
    Write-TextFile (Join-Path $autoGame "Liftoff Micro Drones.exe") "stub exe"
    Write-TextFile (Join-Path $autoGame (Join-Path "BepInEx" (Join-Path "core" "BepInEx.dll"))) "stub core"
    $autoRelease = Join-Path $autoGame "Liftoff Lyrics 1.44.0"
    Copy-Release $release $autoRelease
    $autoBefore = Get-TreeSnapshot $autoGame
    $autoInstall = Invoke-SetupScript (Join-Path $autoRelease "Install.ps1") @()
    Check (($autoInstall.ExitCode -eq 0) -and (Has-Text $autoInstall.Output "folder it sits in") -and (-not ($autoInstall.Output -match '(?m)^FAIL'))) "install finds the game from the folder it sits in" $autoInstall.Output
    $autoUninstall = Invoke-SetupScript (Join-Path $autoRelease "Uninstall.ps1") @()
    Check (($autoUninstall.ExitCode -eq 0) -and (Has-Text $autoUninstall.Output "folder it sits in") -and ((Get-TreeSnapshot $autoGame) -eq $autoBefore)) "uninstall also finds the game from the folder it sits in and restores the folder" $autoUninstall.Output

    # ---------- Find the game from a fake Steam library ----------
    . (Join-Path $repo "FindGame.ps1")
    $steamRoot = Join-Path $work "Fake Steam Root"
    $steamMissingLib = Join-Path $work "Fake Missing Library"
    $steamLib = Join-Path $work "Fake Steam Library"
    $steamGame = Join-Path $steamLib (Join-Path "steamapps" (Join-Path "common" "Liftoff Micro Drones"))
    Write-TextFile (Join-Path $steamGame "winhttp.dll") "stub winhttp"
    Write-TextFile (Join-Path $steamGame "Liftoff Micro Drones.exe") "stub exe"
    Write-TextFile (Join-Path $steamGame (Join-Path "BepInEx" (Join-Path "core" "BepInEx.dll"))) "stub core"
    $vdfPath = Join-Path $steamRoot (Join-Path "steamapps" "libraryfolders.vdf")
    $escapedMissing = $steamMissingLib.Replace('\', '\\')
    $escapedLib = $steamLib.Replace('\', '\\')
    $vdfText = @"
"libraryfolders"
{
    "0"
    {
        "path" "$escapedMissing"
    }
    "1"
    {
        "path" "$escapedLib"
    }
}
"@
    Write-TextFile $vdfPath $vdfText
    $neutral = Join-Path $work (Join-Path "Neutral Place" "Empty Start")
    New-Item -ItemType Directory -Force -Path $neutral | Out-Null
    $steamFound = Find-LiftoffGame -Requested "" -StartDir $neutral -SteamRoot $steamRoot
    Check ([string]::IsNullOrEmpty($steamFound.Problem)) "Steam library finder finds the game without a dragged folder" ("problem: " + $steamFound.Problem + " " + $steamFound.Message)
    Check (([System.IO.Path]::GetFullPath([string]$steamFound.Path) -eq [System.IO.Path]::GetFullPath($steamGame)) -and ($steamFound.FoundBy -eq "Steam library")) "Steam library finder returns the right folder and says Steam library" ("path: " + $steamFound.Path + " by " + $steamFound.FoundBy)

    # ---------- Summary ----------
    if ($script:failed -eq 0) {
        Write-Host ("PASS  Setup test: " + $script:passed + " checks passed, 0 failed") -ForegroundColor Green
        if (-not $Keep) {
            try { Remove-Item -LiteralPath $work -Recurse -Force } catch { }
        }
        exit 0
    }
    Write-Host ("FAIL  Setup test: " + $script:passed + " passed, " + $script:failed + " failed") -ForegroundColor Red
    foreach ($f in $script:failures) { Write-Host ("  - " + $f) -ForegroundColor Red }
    Write-Host ("Folder kept for inspection: " + $work)
    exit 1
}
catch {
    Write-Host ("FAIL  Setup test crashed: " + $_.Exception.Message) -ForegroundColor Red
    Write-Host ("Folder kept for inspection: " + $work)
    exit 1
}
