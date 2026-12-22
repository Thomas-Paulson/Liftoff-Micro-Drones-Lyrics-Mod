# Liftoff Lyrics MediaWatcher 1.161.10
# Liftoff Lyrics - Windows media session watcher.
#
# Reads the song that Windows says is playing (Spotify, a browser tab, VLC, any player
# that reports to the Windows media session) and writes it to nowplaying.txt next to
# the plugin, twice a second. The game reads that small file; nothing is uploaded.
#
# Run by the plugin automatically when the in-process WinRT read is not possible.
# To try it by hand:
#   powershell -ExecutionPolicy Bypass -File MediaWatcher.ps1 -OutFile test.txt
#
# Fields written: title, artist, album, source, source_label, position, duration, rate,
# playing, hasposition, updated. "hasposition=0" means the player gave no place in the song.

param(
    [string]$OutFile = (Join-Path $PSScriptRoot "nowplaying.txt"),
    [int]$MaxMinutes = 480
)

$WatcherVersion = "1.161.10"
$ErrorActionPreference = "Stop"

# 1.161.10: one watcher per output file. A second copy, for example after a game crash
# left one running, exits at once instead of writing the same song file twice.
$OutFile = [System.IO.Path]::GetFullPath($OutFile)
$outDir = Split-Path -Parent $OutFile
if (-not [string]::IsNullOrEmpty($outDir) -and -not [System.IO.Directory]::Exists($outDir)) {
    [Console]::Error.WriteLine("MediaWatcher: output folder not found: $outDir")
    exit 1
}
$lockText = $OutFile.ToUpperInvariant()
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $lockBytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($lockText))
} finally {
    $sha.Dispose()
}
$lockHash = [System.BitConverter]::ToString($lockBytes).Replace("-", "").Substring(0, 24)
$lockName = "LiftoffLyricsMediaWatcher-" + $lockHash
$watcherLock = $null
$ownsLock = $false
try {
    $watcherLock = [System.Threading.Mutex]::new($false, $lockName)
    try {
        $ownsLock = $watcherLock.WaitOne(0)
    } catch [System.Threading.AbandonedMutexException] {
        # The last owner exited or crashed. This copy owns the lock now.
        $ownsLock = $true
    }
} catch {
    # A missing OS mutex facility must never stop the watcher.
    $ownsLock = $true
    $watcherLock = $null
}
if (-not $ownsLock) {
    exit 0
}
# Write numbers with a dot on every Windows display language (nowplaying.txt is read with InvariantCulture).
[System.Threading.Thread]::CurrentThread.CurrentCulture = [System.Globalization.CultureInfo]::InvariantCulture
[System.Threading.Thread]::CurrentThread.CurrentUICulture = [System.Globalization.CultureInfo]::InvariantCulture
Add-Type -AssemblyName System.Runtime.WindowsRuntime | Out-Null

# Windows media session types (WinRT). Present on Windows 10 and 11.
[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType = WindowsRuntime] | Out-Null

$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq "AsTask" -and
        $_.GetParameters().Count -eq 1 -and
        $_.GetParameters()[0].ParameterType.Name -eq "IAsyncOperation``1"
    })[0]

function Await($operation, $resultType) {
    $asTask = $asTaskGeneric.MakeGenericMethod($resultType)
    $task = $asTask.Invoke($null, @($operation))
    $task.Wait(-1) | Out-Null
    $task.Result
}

function Get-SourceLabel([string]$source) {
    if ([string]::IsNullOrWhiteSpace($source)) { return "" }
    $s = $source.ToLowerInvariant()
    if ($s.Contains("spotify")) { return "Spotify" }
    if ($s.Contains("chrome") -or $s.Contains("chromium")) { return "Chrome" }
    if ($s.Contains("msedge") -or $s.Contains("edge")) { return "Edge" }
    if ($s.Contains("firefox")) { return "Firefox" }
    if ($s.Contains("brave")) { return "Brave" }
    if ($s.Contains("opera")) { return "Opera" }
    if ($s.Contains("vivaldi")) { return "Vivaldi" }
    if ($s.Contains("vlc")) { return "VLC" }
    if ($s.Contains("liftoff lyrics local") -or $s.Contains("local file")) { return "Local file" }
    return $source
}

function Get-PlaybackState($session) {
    try {
        $info = $session.GetPlaybackInfo()
        if ($null -eq $info) { return "stopped" }
        $status = "$($info.PlaybackStatus)"
        if ($status -eq "Playing") { return "playing" }
        if ($status -eq "Paused") { return "paused" }
        return "stopped"
    } catch {
        return "stopped"
    }
}

function Test-PlaceholderTitle([string]$sessionKey) {
    if ([string]::IsNullOrEmpty($sessionKey)) { return $true }
    $pipe = $sessionKey.IndexOf("|")
    if ($pipe -lt 0) { return $true }
    $title = $sessionKey.Substring($pipe + 1).Trim()
    $words = @("unknown", "unknown title", "no title", "advertisement", "ad", "ads", "advert",
        "spotify", "youtube", "youtube music", "music", "loading", "connecting")
    foreach ($word in $words) {
        if ($title -eq $word) { return $true }
    }
    return $false
}

function Get-SessionKey($session) {
    try {
        $properties = Await ($session.TryGetMediaPropertiesAsync()) `
            ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
        if ($null -eq $properties) { return "" }
        $title = ""
        $artist = ""
        if ($properties.Title) { $title = "$($properties.Title)".Trim() }
        if ($properties.Artist) { $artist = "$($properties.Artist)".Trim() }
        if ($title.Length -eq 0) { return "" }
        return ($artist + "|" + $title).ToLowerInvariant()
    } catch {
        return ""
    }
}

# Keep every value on one line and stop very long titles from filling the whole file.
# Emoji and other surrogate pairs stay whole; quotes and = are kept as they are.
function Limit-Field([string]$value, [int]$max) {
    if ($null -eq $value) { return "" }
    $s = $value.Replace("`r", " ").Replace("`n", " ").Replace("`t", " ").Replace("`0", "")
    if ($s.Length -gt $max) {
        $cut = $max
        if ($cut -gt 0 -and [char]::IsHighSurrogate($s[$cut - 1])) { $cut-- }
        $s = $s.Substring(0, $cut)
    }
    return $s
}

function Write-NowPlaying([string]$title, [string]$artist, [string]$album, [string]$source,
    [double]$position, [double]$duration, [double]$rate, [bool]$playing, [bool]$hasPosition,
    [string]$state = "stopped") {
    if ($rate -lt 0.05 -or $rate -gt 8.0) { $rate = 1.0 }
    $title = Limit-Field $title 1000
    $artist = Limit-Field $artist 500
    $album = Limit-Field $album 500
    $source = Limit-Field $source 500
    $state = Limit-Field $state 20
    $sourceLabel = Get-SourceLabel $source
    $stamp = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() / 1000.0
    $text = "# liftofflyrics-watcher=$WatcherVersion`ntitle=$title`nartist=$artist`nalbum=$album`nsource=$source`nsource_label=$sourceLabel`n" +
            ("position={0:0.000}`n" -f $position) +
            ("duration={0:0.000}`n" -f $duration) +
            ("rate={0:0.###}`n" -f $rate) +
            ("playing={0}`n" -f ([int]$playing)) +
            ("state=$state`n") +
            ("hasposition={0}`n" -f ([int]$hasPosition)) +
            ("updated={0:0.000}`n" -f $stamp)
    # 1.120.0: write a flushed temp file and swap it in. A reader never sees a half line,
    # and a locked destination keeps the complete old file for the next pass.
    $temp = "$OutFile.tmp"
    try {
        $bytes = (New-Object System.Text.UTF8Encoding($false)).GetBytes($text)
        $stream = [System.IO.File]::Open($temp, [System.IO.FileMode]::Create,
            [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        try {
            $stream.Write($bytes, 0, $bytes.Length)
            $stream.Flush($true)
        } finally {
            $stream.Dispose()
        }

        if (-not [System.IO.File]::Exists($OutFile)) {
            [System.IO.File]::Move($temp, $OutFile)
        } else {
            try {
                [System.IO.File]::Replace($temp, $OutFile, $null)
            } catch {
                [System.IO.File]::Copy($temp, $OutFile, $true)
                try { [System.IO.File]::Delete($temp) } catch { }
            }
        }
    } catch {
        try { if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) } } catch { }
    }
}

$manager = $null
$deadline = (Get-Date).AddMinutes([Math]::Max(1, $MaxMinutes))
$lastSessionId = ""
$lastSongKey = ""

try {
while ((Get-Date) -lt $deadline) {
    try {
        if (-not [string]::IsNullOrEmpty($outDir) -and -not [System.IO.Directory]::Exists($outDir)) { break }
        if ($null -eq $manager) {
            $manager = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) `
                ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
        }

        # Priority by what holds the audio: playing beats paused, paused beats stopped.
        # An advert or site-only title cannot beat a real song in the same state. Then the
        # one already used for the current song wins, then the last session used. This
        # keeps two open players from swapping the song back and forth.
        $sessions = @()
        foreach ($candidate in $manager.GetSessions()) { $sessions += $candidate }
        $session = $null
        if ($sessions.Count -gt 0) {
            $entries = @()
            $playingCount = 0
            foreach ($candidate in $sessions) {
                $state = Get-PlaybackState $candidate
                $isPlaying = ($state -eq "playing")
                if ($isPlaying) { $playingCount++ }
                $entries += [pscustomobject]@{
                    Session = $candidate
                    Id = "$($candidate.SourceAppUserModelId)"
                    Playing = $isPlaying
                    State = $state
                    Key = ""
                }
            }

            if ($playingCount -ne 1) {
                foreach ($entry in $entries) {
                    if ($playingCount -gt 1 -and -not $entry.Playing) { continue }
                    $entry.Key = Get-SessionKey $entry.Session
                }
            }

            $best = $null
            $bestRank = -1
            foreach ($entry in $entries) {
                $rank = 1000
                if ($entry.State -eq "playing") { $rank = 3000 }
                elseif ($entry.State -eq "paused") { $rank = 2000 }
                if ($entry.Key.Length -gt 0 -and $lastSongKey.Length -gt 0 -and $entry.Key -eq $lastSongKey) { $rank += 100 }
                if ($entry.Id.Length -gt 0 -and $lastSessionId.Length -gt 0 -and $entry.Id -eq $lastSessionId) { $rank += 10 }
                if ($entry.Key.Length -gt 0 -and -not (Test-PlaceholderTitle $entry.Key)) { $rank += 1 }
                if ($rank -gt $bestRank) {
                    $bestRank = $rank
                    $best = $entry
                }
            }

            if ($null -ne $best) {
                $session = $best.Session
                if ($best.Id.Length -gt 0) { $lastSessionId = $best.Id }
            }
        }

        if ($null -eq $session) {
            Write-NowPlaying "" "" "" "" 0 0 1.0 $false $false "stopped"
            Start-Sleep -Milliseconds 500
            continue
        }

        $properties = Await ($session.TryGetMediaPropertiesAsync()) `
            ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
        $timeline = $session.GetTimelineProperties()
        $playback = $session.GetPlaybackInfo()

        $title = ""
        $artist = ""
        $album = ""
        if ($null -ne $properties) {
            if ($properties.Title) { $title = $properties.Title }
            if ($properties.Artist) { $artist = $properties.Artist }
            if ($properties.AlbumTitle) { $album = $properties.AlbumTitle }
        }

        $source = ""
        if ($session.SourceAppUserModelId) { $source = $session.SourceAppUserModelId }

        $playing = $false
        $state = "stopped"
        $rate = 1.0
        if ($null -ne $playback) {
            $statusText = "$($playback.PlaybackStatus)"
            if ($statusText -eq "Playing") { $state = "playing" }
            elseif ($statusText -eq "Paused") { $state = "paused" }
            $playing = ($state -eq "playing")
            try {
                $rateValue = [double]$playback.PlaybackRate
                if ($rateValue -gt 0.05 -and $rateValue -lt 8.0) { $rate = $rateValue }
            } catch {
                $rate = 1.0
            }
        }

        $position = 0.0
        $duration = 0.0
        $hasPosition = $false
        if ($null -ne $timeline) {
            $position = $timeline.Position.TotalSeconds
            $duration = $timeline.EndTime.TotalSeconds
            $updated = $timeline.LastUpdatedTime
            # A timeline the player never updates, and that stays at 0:00, says nothing
            # about the song's place. Duration alone is not a position.
            $hasPosition = ($updated -ne [DateTimeOffset]::MinValue) -or ($position -gt 0.01)

            # The timeline gives the place at LastUpdatedTime. Add the time since then, so
            # the words start at the right second even between two writes. Keep projecting
            # for the whole song: a 30 s cap made long videos jump back to the last update
            # and loop the lyrics. PlaybackRate keeps paused, slowed and sped-up video right.
            if ($hasPosition -and $playing -and ($updated -ne [DateTimeOffset]::MinValue)) {
                $elapsed = ([DateTimeOffset]::UtcNow - $updated).TotalSeconds
                if ($elapsed -gt 0) { $position = $position + $elapsed * $rate }
            }

            if ($position -lt 0) { $position = 0.0 }
            if ($duration -gt 0 -and $position -gt $duration) { $position = $duration }
        }

        $title = $title.Replace("`r", " ").Replace("`n", " ")
        $artist = $artist.Replace("`r", " ").Replace("`n", " ")
        $album = $album.Replace("`r", " ").Replace("`n", " ")

        # Remember the current song so the next pass keeps the same player when two play.
        if ($title.Length -gt 0) {
            $lastSongKey = ($artist.Trim() + "|" + $title.Trim()).ToLowerInvariant()
        }

        Write-NowPlaying $title $artist $album $source $position $duration $rate $playing $hasPosition $state
    } catch {
        # The session can vanish between calls. Start over on the next pass.
        $manager = $null
        Write-NowPlaying "" "" "" "" 0 0 1.0 $false $false "stopped"
    }

    Start-Sleep -Milliseconds 500
}

    # 1.161.10: a clean exit writes the stopped state, so no old song is left in the file.
    Write-NowPlaying "" "" "" "" 0 0 1.0 $false $false "stopped"
} finally {
    try {
        $temp = "$OutFile.tmp"
        if ([System.IO.File]::Exists($temp)) { [System.IO.File]::Delete($temp) }
    } catch { }
    if ($null -ne $watcherLock) {
        try { if ($ownsLock) { $watcherLock.ReleaseMutex() } } catch { }
        try { $watcherLock.Dispose() } catch { }
    }
}
