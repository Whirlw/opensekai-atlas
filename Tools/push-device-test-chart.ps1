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
    $destination = "/sdcard/Android/data/$Package/files/CustomMusicScores/$PackageDirectoryName"

    $mkdir = Invoke-Adb ($target + @('shell', 'mkdir', '-p', $destination))
    if (-not $mkdir.Ok) {
        throw "adb shell mkdir failed. $($mkdir.ErrorText)"
    }

    foreach ($file in $files) {
        # Wi-Fi is slower than USB, so give each file room.
        $push = Invoke-Adb ($target + @('push', $file.FullName, "$destination/$($file.Name)")) -TimeoutSeconds 300
        if (-not $push.Ok) {
            throw "adb push failed for $($file.Name). $($push.ErrorText)"
        }
    }

    # Release builds are not debuggable, so when the app has never run there is no app-owned
    # CustomMusicScores folder yet and the one adb just created belongs to shell. The player then
    # fails with "Access to the path ... is denied" until the folder is world readable.
    $null = Invoke-Adb ($target + @('shell', 'chmod', '-R', '777', "/sdcard/Android/data/$Package/files/CustomMusicScores"))

    Write-Host "Pushed $($files.Count) files to $destination on $($target[1])"
    Write-Host "Restart the app, press refresh, then play the 'Test' row (221 notes)."
}
finally {
    Pop-Location
}
