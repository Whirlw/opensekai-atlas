#Requires -Version 7.0
# Pushes the short baseline chart to a connected Android device so the on-device gate
# takes ~35 s instead of a full song. Works over USB or Wi-Fi (Tools/connect-android-wifi.ps1).
#
# Usage:
#   pwsh Tools/push-device-test-chart.ps1
#   pwsh Tools/push-device-test-chart.ps1 -Device 192.168.31.120:5555 -Package io.github.opensekai
param(
    [string]$Adb,
    [string]$Package = "io.github.opensekai",
    [string]$Fixture = "Tools/fixtures/baseline_tap",
    # One folder name: the folder is emptied before the push.
    [ValidatePattern('^(?!\.{1,2}$)[^/\\\s]+$')]
    [string]$PackageDirectoryName = "Baseline_Tap_120_BPM_codexbaseline20261101tap",
    [string]$Device
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot 'lib/AndroidAdb.psm1') -Force

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    if (-not (Test-Path $Fixture)) {
        throw "Fixture not found at '$Fixture'. It ships with the repository under Tools/fixtures/."
    }

    $files = Get-ChildItem $Fixture -File | Where-Object { $_.Extension -ne ".meta" }
    if ($files.Count -eq 0) {
        throw "Fixture '$Fixture' has no files to push."
    }

    $null = Resolve-AdbPath -Adb $Adb
    $target = @('-s', (Select-AdbDevice -Device $Device).Serial)
    $scores = "/sdcard/Android/data/$Package/files/CustomMusicScores"
    $destination = "$scores/$PackageDirectoryName"

    # adb push cannot write into Android/data/<package> on every device. That directory is setgid, and on
    # HyperOS (Android 14) adbd's fchown after the write is refused: "remote fchown failed: Operation not
    # permitted". Push to /data/local/tmp instead and copy on the device, where no chown happens.
    $stage = "/data/local/tmp/opensekai-push-$([Guid]::NewGuid().ToString('N').Substring(0, 8))"
    # The folder starts empty, so files an older fixture had and this one dropped do not stay behind.
    $mkdir = Invoke-Adb ($target + @('shell', "rm -rf '$destination' && mkdir -p '$destination' '$stage'"))
    if (-not $mkdir.Ok) {
        throw "adb shell mkdir failed. $($mkdir.ErrorText)"
    }

    try {
        foreach ($file in $files) {
            # Wi-Fi is slower than USB, so give each file room.
            $push = Invoke-Adb ($target + @('push', $file.FullName, "$stage/$($file.Name)")) -TimeoutSeconds 300
            if (-not $push.Ok) {
                throw "adb push failed for $($file.Name). $($push.ErrorText)"
            }
        }
        $copy = Invoke-Adb ($target + @('shell', "cp '$stage'/* '$destination/'")) -TimeoutSeconds 60
        if (-not $copy.Ok) {
            throw "Copying from $stage to $destination failed. $($copy.ErrorText) $($copy.Output)".Trim()
        }
    }
    finally {
        $null = Invoke-Adb ($target + @('shell', 'rm', '-rf', $stage))
    }

    $listing = Invoke-Adb ($target + @('shell', "stat -c '%s %n' '$destination'/*"))
    $remoteSizes = @{}
    foreach ($line in ($listing.Output -split '\r?\n')) {
        if ($line -match '^(\d+) .*/([^/]+)$') { $remoteSizes[$Matches[2]] = [long]$Matches[1] }
    }
    $mismatched = @($files | Where-Object { $remoteSizes[$_.Name] -ne $_.Length })
    if ($mismatched.Count) {
        throw "Files on the device do not match the fixture: $($mismatched.Name -join ', ')"
    }

    # Release builds are not debuggable, so when the app has never run there is no app-owned
    # CustomMusicScores folder yet and the one adb just created belongs to shell. The player then
    # fails with "Access to the path ... is denied" until the folder is world readable. Only the
    # folders this push made are opened up, not the player's other songs.
    $null = Invoke-Adb ($target + @('shell', 'chmod', '777', $scores))
    $null = Invoke-Adb ($target + @('shell', 'chmod', '-R', '777', $destination))

    Write-Host "Pushed $($files.Count) files to $destination on $($target[1])"
    Write-Host "Restart the app, press refresh, then play the 'Test' row (expect 1,000,000 / S with 221 judged notes)."
}
finally {
    Pop-Location
}
