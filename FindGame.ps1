# Shared game-folder finder for INSTALL.bat, UNINSTALL.bat, Collect.bat and Verify.bat.
# Works in Windows PowerShell 5.1 and PowerShell 7. Reads only; changes nothing.

function Add-LiftoffUnique {
    param([System.Collections.Generic.List[string]]$List, [string]$Value)
    if ($null -eq $List) { return }
    if ([string]::IsNullOrWhiteSpace($Value)) { return }
    $clean = $Value.Trim().Trim('"')
    if ($clean.Length -eq 0) { return }
    foreach ($item in $List) {
        if ([string]::Equals($item, $clean, [System.StringComparison]::OrdinalIgnoreCase)) { return }
    }
    $List.Add($clean)
}

function Get-LiftoffSteamRoots {
    $roots = New-Object 'System.Collections.Generic.List[string]'
    $places = @(
        @{ Key = "HKCU:\Software\Valve\Steam"; Names = @("SteamPath", "InstallPath") },
        @{ Key = "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam"; Names = @("InstallPath") },
        @{ Key = "HKLM:\SOFTWARE\Valve\Steam"; Names = @("InstallPath") }
    )
    foreach ($place in $places) {
        try {
            $props = Get-ItemProperty -LiteralPath $place.Key -ErrorAction Stop
            foreach ($name in $place.Names) {
                $value = $props.$name
                if (-not [string]::IsNullOrWhiteSpace($value)) {
                    Add-LiftoffUnique $roots ([string]$value)
                }
            }
        }
        catch {
        }
    }

    $x86 = $env:ProgramFiles
    try { $x86 = [string]${env:ProgramFiles(x86)} } catch { }
    if (-not [string]::IsNullOrWhiteSpace($x86)) {
        Add-LiftoffUnique $roots (Join-Path $x86 "Steam")
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        Add-LiftoffUnique $roots (Join-Path $env:ProgramFiles "Steam")
    }
    return $roots
}

function Get-LiftoffSteamLibraryFolders {
    param([string]$SteamRoot)
    $libs = New-Object 'System.Collections.Generic.List[string]'
    if ([string]::IsNullOrWhiteSpace($SteamRoot)) { return $libs }
    Add-LiftoffUnique $libs $SteamRoot

    $vdf = Join-Path (Join-Path $SteamRoot "steamapps") "libraryfolders.vdf"
    if (-not (Test-Path -LiteralPath $vdf -PathType Leaf)) { return $libs }
    try {
        $text = [System.IO.File]::ReadAllText($vdf)
        foreach ($match in [regex]::Matches($text, '"path"\s+"([^"]+)"')) {
            $value = $match.Groups[1].Value -replace '\\\\', '\'
            Add-LiftoffUnique $libs $value
        }
        foreach ($line in ($text -split "`r?`n")) {
            $old = [regex]::Match($line, '^\s*"\d+"\s+"([^"]+)"\s*$')
            if ($old.Success) {
                $value = $old.Groups[1].Value -replace '\\\\', '\'
                Add-LiftoffUnique $libs $value
            }
        }
    }
    catch {
    }
    return $libs
}

function Get-LiftoffSteamGameCandidates {
    param([string]$SteamRoot)
    $candidates = New-Object 'System.Collections.Generic.List[string]'
    foreach ($lib in (Get-LiftoffSteamLibraryFolders $SteamRoot)) {
        $common = Join-Path (Join-Path $lib "steamapps") "common"
        Add-LiftoffUnique $candidates (Join-Path $common "Liftoff Micro Drones")
        if (Test-Path -LiteralPath $common -PathType Container) {
            try {
                foreach ($dir in (Get-ChildItem -LiteralPath $common -Directory -ErrorAction SilentlyContinue)) {
                    if ($dir.Name -like "*Liftoff*Micro*Drones*") {
                        Add-LiftoffUnique $candidates $dir.FullName
                    }
                }
            }
            catch {
            }
        }
    }
    return $candidates
}

function Set-LiftoffGameStatus {
    param($Result)
    $path = [string]$Result.Path
    if (-not (Test-Path -LiteralPath (Join-Path $path "winhttp.dll") -PathType Leaf)) {
        $Result.Problem = "winhttp"
        $Result.Message = "winhttp.dll is missing in " + $path + ". Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3, install it into the game folder, then try again. Nothing was changed."
        return
    }
    $core = Join-Path (Join-Path $path "BepInEx") "core"
    if (-not (Test-Path -LiteralPath $core -PathType Container)) {
        $Result.Problem = "core"
        $Result.Message = "BepInEx\core is missing in " + $path + ". Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3, install it into the game folder, then try again. Nothing was changed."
        return
    }
    if (-not (Test-Path -LiteralPath (Join-Path $core "BepInEx.dll") -PathType Leaf)) {
        $Result.Problem = "core"
        $Result.Message = "BepInEx\core is missing BepInEx.dll in " + $path + ". Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3, install it into the game folder, then try again. Nothing was changed."
        return
    }
    $Result.Problem = ""
    $Result.Message = ""
}

function Find-LiftoffGame {
    param(
        [string]$Requested = "",
        [string]$StartDir = "",
        [string]$SteamRoot = ""
    )
    $result = @{ Path = ""; FoundBy = ""; Problem = ""; Message = "" }

    # 1. A game folder dragged onto INSTALL.bat or UNINSTALL.bat.
    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        $path = $Requested.Trim().Trim('"')
        if (-not (Test-Path -LiteralPath $path -PathType Container)) {
            $result.Problem = "folder"
            $result.Message = "Game folder not found: " + $path + ". Drag the game folder onto INSTALL.bat or UNINSTALL.bat."
            return $result
        }
        $result.Path = (Resolve-Path -LiteralPath $path).Path
        $result.FoundBy = "dragged folder"
        Set-LiftoffGameStatus $result
        return $result
    }

    # 2. The folder the installer sits in, or a parent folder.
    $dir = $StartDir
    for ($i = 0; $i -lt 9; $i++) {
        if ([string]::IsNullOrWhiteSpace($dir)) { break }
        if (Test-Path -LiteralPath $dir -PathType Container) {
            $hasWin = Test-Path -LiteralPath (Join-Path $dir "winhttp.dll") -PathType Leaf
            $hasCore = Test-Path -LiteralPath (Join-Path (Join-Path $dir "BepInEx") "core") -PathType Container
            $hasExe = Test-Path -LiteralPath (Join-Path $dir "Liftoff Micro Drones.exe") -PathType Leaf
            if ($hasWin -or $hasCore -or $hasExe) {
                $result.Path = [System.IO.Path]::GetFullPath($dir)
                $result.FoundBy = "folder it sits in"
                Set-LiftoffGameStatus $result
                return $result
            }
        }
        $parent = Split-Path -Parent $dir
        if ([string]::IsNullOrWhiteSpace($parent)) { break }
        if ($parent -eq $dir) { break }
        $dir = $parent
    }

    # 3. Steam: the registry and the Steam library folders, then the common folder.
    $roots = New-Object 'System.Collections.Generic.List[string]'
    if (-not [string]::IsNullOrWhiteSpace($SteamRoot)) {
        Add-LiftoffUnique $roots $SteamRoot
    }
    else {
        foreach ($root in (Get-LiftoffSteamRoots)) {
            Add-LiftoffUnique $roots $root
        }
    }

    $incomplete = $null
    foreach ($root in $roots) {
        if (-not (Test-Path -LiteralPath $root -PathType Container)) { continue }
        foreach ($candidate in (Get-LiftoffSteamGameCandidates $root)) {
            if (-not (Test-Path -LiteralPath $candidate -PathType Container)) { continue }
            $probe = @{ Path = [System.IO.Path]::GetFullPath($candidate); FoundBy = "Steam library"; Problem = ""; Message = "" }
            Set-LiftoffGameStatus $probe
            if ([string]::IsNullOrEmpty($probe.Problem)) { return $probe }
            if ($null -eq $incomplete) { $incomplete = $probe }
        }
    }
    if ($null -ne $incomplete) { return $incomplete }

    $result.Problem = "notfound"
    $result.Message = "No Liftoff Micro Drones game folder found with winhttp.dll and BepInEx\core. Get BepInEx 5.4.23.3 from https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3 and install it into the game folder, or drag the game folder onto the .bat file you ran. Nothing was changed."
    return $result
}
