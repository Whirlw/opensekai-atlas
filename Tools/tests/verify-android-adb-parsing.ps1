#requires -Version 7.0
# Checks the adb output parsers and device selection in Tools/lib/AndroidAdb.psm1 without a device.
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../lib/AndroidAdb.psm1') -Force

function Assert-Equal($Actual, $Expected, [string]$What) {
    if ("$Actual" -cne "$Expected") { throw "$What`: expected '$Expected', got '$Actual'." }
}

function Assert-Throws([scriptblock]$Action, [string]$Pattern, [string]$What) {
    try { & $Action }
    catch {
        if ($_.Exception.Message -notmatch $Pattern) { throw "$What`: wrong error '$($_.Exception.Message)'." }
        return
    }
    throw "$What`: no error."
}

$list = @'
* daemon not running; starting now at tcp:5037
List of devices attached
FENRBAYH796XQCB6       device product:xaga model:22041216C device:xaga transport_id:4
192.168.31.120:5555    device product:xaga model:22041216C device:xaga transport_id:5
adb-3B164A00Y5600000-AbC123._adb-tls-connect._tcp device product:PLQ110 model:PLQ110 device:OP5D0DL1 transport_id:6
192.168.31.121:5555    offline
emulator-5554          unauthorized transport_id:7

'@
$devices = @(ConvertFrom-AdbDeviceList $list)
Assert-Equal $devices.Count 5 'device count'
Assert-Equal ($devices.Kind -join ',') 'usb,tcp,mdns,tcp,emulator' 'kinds'
Assert-Equal ($devices.Transport -join ',') 'usb,wifi,wifi,wifi,emulator' 'transports'
Assert-Equal ($devices.State -join ',') 'device,device,device,offline,unauthorized' 'states'
Assert-Equal $devices[2].Model 'PLQ110' 'mDNS model'
Assert-Equal $devices[0].TransportId '4' 'transport id'
Assert-Equal (Get-AdbTransportKind '[fe80::1]:5555') 'tcp' 'IPv6 serial'
Assert-Equal (Get-AdbTransportKind 'adb-X-y._adb._tcp.') 'mdns' 'legacy mDNS serial'
Assert-Equal (@(ConvertFrom-AdbDeviceList '').Count) 0 'empty list'

$ip = @'
1: lo    inet 127.0.0.1/8 scope host lo\       valid_lft forever preferred_lft forever
14: rmnet_data0    inet 10.12.3.4/30 scope global rmnet_data0\       valid_lft forever preferred_lft forever
31: wlan1    inet 192.168.43.1/24 brd 192.168.43.255 scope global wlan1\       valid_lft forever preferred_lft forever
30: wlan0    inet 192.168.31.120/24 brd 192.168.31.255 scope global wlan0\       valid_lft forever preferred_lft forever
'@
Assert-Equal (Find-AndroidWifiAddress $ip) '192.168.31.120' 'Wi-Fi address'
Assert-Equal (Find-AndroidWifiAddress '1: lo    inet 127.0.0.1/8 scope host lo') '' 'no Wi-Fi address'

$mdns = @'
List of discovered mdns services
adb-3B164A00Y5600000-AbC123	_adb-tls-pairing._tcp	192.168.31.121:41235
adb-3B164A00Y5600000-AbC123	_adb-tls-connect._tcp.	192.168.31.121:39819
'@
$services = @(ConvertFrom-AdbMdnsServiceList $mdns)
Assert-Equal $services.Count 2 'mDNS services'
Assert-Equal $services[1].Type '_adb-tls-connect._tcp' 'mDNS type'
Assert-Equal $services[1].Address '192.168.31.121:39819' 'mDNS address'

$savedSerial = $env:ANDROID_SERIAL
try {
    $env:ANDROID_SERIAL = $null
    $samePhone = { param($Serial) if ($Serial -like 'adb-*') { '3B164A00Y5600000' } else { 'FENRBAYH796XQCB6' } }
    $onePhone = @(ConvertFrom-AdbDeviceList ($list -replace '(?m)^adb-.*$', ''))

    $picked = Select-AdbDeviceFromList -Devices $onePhone -GetPhysicalSerial $samePhone
    Assert-Equal $picked.Serial '192.168.31.120:5555' 'same phone on USB and Wi-Fi prefers Wi-Fi'
    $picked = Select-AdbDeviceFromList -Devices $onePhone -Transport Usb -GetPhysicalSerial $samePhone
    Assert-Equal $picked.Serial 'FENRBAYH796XQCB6' 'USB on request'
    Assert-Throws { Select-AdbDeviceFromList -Devices $devices -GetPhysicalSerial $samePhone } 'More than one' 'two phones'
    Assert-Throws { Select-AdbDeviceFromList -Devices $devices -Device '192.168.31.121:5555' -GetPhysicalSerial $samePhone } `
        'not ready[\s\S]*Wi-Fi link dropped' 'offline device'
    Assert-Throws { Select-AdbDeviceFromList -Devices @() -GetPhysicalSerial $samePhone } 'no devices' 'no devices'
    Assert-Throws { Select-AdbDeviceFromList -Devices $onePhone -GetPhysicalSerial { param($Serial) '' } } 'More than one' 'unknown serials'

    $env:ANDROID_SERIAL = 'FENRBAYH796XQCB6'
    $picked = Select-AdbDeviceFromList -Devices $devices -GetPhysicalSerial $samePhone
    Assert-Equal $picked.Serial 'FENRBAYH796XQCB6' 'ANDROID_SERIAL'
    $picked = Select-AdbDeviceFromList -Devices $devices -Device '192.168.31.120:5555' -GetPhysicalSerial $samePhone
    Assert-Equal $picked.Serial '192.168.31.120:5555' '-Device wins over ANDROID_SERIAL'
}
finally { $env:ANDROID_SERIAL = $savedSerial }

Write-Host 'Android adb parsing checks passed.'
