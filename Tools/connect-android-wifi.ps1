#Requires -Version 7.0
<#
.SYNOPSIS
Connects an Android phone to adb over Wi-Fi so the other Android tools run without a cable.
.DESCRIPTION
The phone and this PC must be on the same network. Each mode ends with a device that `adb devices` lists
as ip:port or as an mDNS name; the other tools in Tools/ then pick it like a USB device.

  (default)    The phone is on USB. Switches its adbd to TCP port 5555, then connects to its Wi-Fi
               address. Reuses the USB authorization. Lasts until the phone reboots.
  -Pair        Android 11+ wireless debugging, no cable: pairs with the code the phone shows, then
               connects to the address the phone advertises.
  -Connect     Reconnects to a known address, after the link dropped or the address changed.
  -Disconnect  Drops Wi-Fi connections. -CloseTcpPort also stops the phone listening on the TCP port.

Writes the connected serial to the pipeline. See docs/operations/android-wireless-adb.md.
.EXAMPLE
./Tools/connect-android-wifi.ps1
.EXAMPLE
./Tools/connect-android-wifi.ps1 -Pair 192.168.31.120:41235
.EXAMPLE
./Tools/connect-android-wifi.ps1 -Connect 192.168.31.120:5555
.EXAMPLE
./Tools/connect-android-wifi.ps1 -Disconnect -CloseTcpPort
#>
[CmdletBinding(DefaultParameterSetName = 'FromUsb')]
param(
    [Parameter(ParameterSetName = 'FromUsb')]
    [Parameter(ParameterSetName = 'Disconnect')]
    [string]$Device,
    [Parameter(ParameterSetName = 'FromUsb')]
    [ValidateRange(1024, 65535)]
    [int]$Port = 5555,
    [Parameter(ParameterSetName = 'FromUsb')]
    [ValidatePattern('^\d{1,3}(\.\d{1,3}){3}$')]
    [string]$Address,

    [Parameter(Mandatory, ParameterSetName = 'Pair')]
    [ValidatePattern('^[^\s:]+:\d+$')]
    [string]$Pair,
    [Parameter(ParameterSetName = 'Pair')]
    [string]$Code,

    [Parameter(Mandatory, ParameterSetName = 'Connect')]
    [Parameter(ParameterSetName = 'Pair')]
    [ValidatePattern('^[^\s:]+:\d+$')]
    [string]$Connect,

    [Parameter(Mandatory, ParameterSetName = 'Disconnect')]
    [switch]$Disconnect,
    [Parameter(ParameterSetName = 'Disconnect')]
    [switch]$CloseTcpPort,

    [string]$Adb
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'lib/AndroidAdb.psm1') -Force
$null = Resolve-AdbPath -Adb $Adb

function Get-ListedDevice([string]$Serial) {
    Get-AdbDevice | Where-Object { $_.Serial -ceq $Serial } | Select-Object -First 1
}

function Connect-WifiTarget([string]$Target, [int]$TimeoutSeconds = 20) {
    # adb connect exits 0 even when it fails, so judge by the state adb lists afterwards.
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $message = ''
    while ($true) {
        $entry = Get-ListedDevice $Target
        if ($entry -and $entry.State -eq 'device') { return $entry }
        if ([DateTime]::UtcNow -ge $deadline) { break }
        if ($entry -and $entry.State -eq 'offline') { $null = Invoke-Adb @('disconnect', $Target) }
        if (-not $entry -or $entry.State -eq 'offline') {
            $result = Invoke-Adb @('connect', $Target) -TimeoutSeconds 10
            $message = (@($result.Output.Trim(), $result.ErrorText) | Where-Object { $_ }) -join ' '
        }
        Start-Sleep -Seconds 1
    }
    $state = if (-not $entry) { 'adb does not list it.' }
    elseif ($entry.State -eq 'unauthorized') { 'adb lists it as unauthorized; accept the debugging prompt on the phone and run -Connect again.' }
    else { "adb lists it as $($entry.State)." }
    throw "Could not connect to $Target over Wi-Fi. $state $message`nCheck that the phone and this PC are on the same network and that the address is current."
}

function Write-Connected($Entry) {
    $name = if ($Entry.Model) { $Entry.Model } else { 'The phone' }
    Write-Host "$name is connected over Wi-Fi as $($Entry.Serial)."
    Write-Host "Tools pick it while it is the only phone. Otherwise pass -Device '$($Entry.Serial)' or set `$env:ANDROID_SERIAL = '$($Entry.Serial)'."
    Write-AdbPathWarning
    Write-Output $Entry.Serial
}

switch ($PSCmdlet.ParameterSetName) {
    'FromUsb' {
        $devices = Get-AdbDevice
        $usbReady = @($devices | Where-Object { $_.State -eq 'device' -and $_.Transport -eq 'usb' })
        $usb = if ($Device) { $usbReady | Where-Object { $_.Serial -ceq $Device } | Select-Object -First 1 }
        elseif ($usbReady.Count -eq 1) { $usbReady[0] }
        if (-not $usb) {
            $headline = if ($Device) { "'$Device' is not a ready USB device." }
            elseif ($usbReady.Count) { 'More than one phone on USB. Pick one with -Device.' }
            else { 'No authorized phone on USB. Plug it in with USB debugging on, or use -Pair for Android 11+ wireless debugging.' }
            throw (Format-AdbDeviceProblem $headline $devices)
        }

        $ip = $Address
        if (-not $ip) {
            $interfaces = Invoke-Adb @('-s', $usb.Serial, 'shell', 'ip', '-o', '-f', 'inet', 'addr', 'show')
            $ip = Find-AndroidWifiAddress $interfaces.Output
        }
        if (-not $ip) {
            throw "Could not find a Wi-Fi address on $($usb.Serial). Join the phone to Wi-Fi, or pass -Address with the IP shown in the phone's Wi-Fi details."
        }

        $target = "${ip}:$Port"
        $existing = $devices | Where-Object { $_.Serial -ceq $target -and $_.State -eq 'device' }
        if (-not $existing) {
            # adbd restarts to listen on the port, so the USB link drops for a moment.
            $tcpip = Invoke-Adb @('-s', $usb.Serial, 'tcpip', "$Port") -TimeoutSeconds 20
            if (-not $tcpip.Ok) { throw "adb tcpip failed on $($usb.Serial). $($tcpip.ErrorText) $($tcpip.Output)".Trim() }
            Start-Sleep -Seconds 2
        }
        $connected = Connect-WifiTarget $target
        Write-Host 'The phone listens on this port until it reboots. Close it with -Disconnect -CloseTcpPort.'
        Write-Connected $connected
    }

    'Pair' {
        if (-not $Code) { $Code = Read-Host "Pairing code shown on the phone for $Pair" }
        if ($Code -notmatch '^\d{6}$') { throw 'The pairing code is six digits.' }
        $pairing = Invoke-Adb @('pair', $Pair, $Code) -TimeoutSeconds 30
        $text = "$($pairing.Output) $($pairing.ErrorText)".Trim()
        if ($text -notmatch 'Successfully paired to \S+ \[guid=(?<guid>[^\]]+)\]') {
            throw "Pairing with $Pair failed: $text`nUse the address and code from 'Pair device with pairing code' while that dialog is still open."
        }
        $guid = $Matches.guid
        Write-Host "Paired ($guid)."

        if ($Connect) {
            Write-Connected (Connect-WifiTarget $Connect)
            break
        }
        # adb connects to paired phones it discovers over mDNS by itself. Wait for that, then fall back
        # to the connect address the phone advertises.
        $deadline = [DateTime]::UtcNow.AddSeconds(15)
        $advertised = $null
        while ([DateTime]::UtcNow -lt $deadline) {
            $auto = Get-AdbDevice | Where-Object { $_.State -eq 'device' -and $_.Serial.StartsWith("$guid.", [StringComparison]::Ordinal) } |
                Select-Object -First 1
            if ($auto) {
                Write-Connected $auto
                return
            }
            $services = Invoke-Adb @('mdns', 'services')
            $advertised = ConvertFrom-AdbMdnsServiceList $services.Output |
                Where-Object { $_.Name -ceq $guid -and $_.Type -eq '_adb-tls-connect._tcp' } | Select-Object -First 1
            if ($advertised) { break }
            Start-Sleep -Seconds 1
        }
        if (-not $advertised) {
            throw "Paired, but the phone's connect address did not show up over mDNS. Run -Connect with the IP address and port on the phone's Wireless debugging screen."
        }
        Write-Connected (Connect-WifiTarget $advertised.Address)
    }

    'Connect' {
        Write-Connected (Connect-WifiTarget $Connect)
    }

    'Disconnect' {
        $wifi = @(Get-AdbDevice | Where-Object Transport -eq 'wifi')
        $targets = if ($Device) { @($wifi | Where-Object { $_.Serial -ceq $Device }) } else { $wifi }
        if ($Device -and -not $targets) { throw (Format-AdbDeviceProblem "'$Device' is not a Wi-Fi connection." $wifi) }
        if (-not $targets) { Write-Host 'No Wi-Fi connections.'; return }
        foreach ($entry in $targets) {
            if ($CloseTcpPort -and $entry.Kind -eq 'tcp' -and $entry.State -eq 'device') {
                # adbd goes back to USB only and closes the port; this also ends the connection.
                $usbMode = Invoke-Adb @('-s', $entry.Serial, 'usb')
                if ($usbMode.Ok) { Write-Host "$($entry.Serial): no longer listening on TCP." }
                else { Write-Warning "$($entry.Serial): could not close the TCP port. $($usbMode.ErrorText)" }
            }
            elseif ($CloseTcpPort -and $entry.Kind -eq 'mdns') {
                Write-Host "$($entry.Serial): turn off Wireless debugging on the phone to stop it listening."
            }
            $result = Invoke-Adb @('disconnect', $entry.Serial)
            Write-Host "$($entry.Serial): $(($result.Output + ' ' + $result.ErrorText).Trim())"
        }
    }
}
