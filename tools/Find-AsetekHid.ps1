# Lists the HID interfaces of connected Asetek devices with VID/PID and usage page.
# Run in PowerShell:  powershell -ExecutionPolicy Bypass -File .\Find-AsetekHid.ps1
# Paste the output back to Claude.

$devices = Get-PnpDevice -PresentOnly | Where-Object {
    $_.InstanceId -match '^HID\\' -and (
        $_.FriendlyName -match 'Asetek|Forte|Invicta|La Prima|RaceHub' -or
        $_.Manufacturer -match 'Asetek'
    )
}

if (-not $devices) {
    Write-Host "No HID device named Asetek found. Listing all HID devices with their parent USB device instead:" -ForegroundColor Yellow
    $devices = Get-PnpDevice -PresentOnly -Class HIDClass
}

$devices | ForEach-Object {
    $parent = (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName 'DEVPKEY_Device_Parent' -ErrorAction SilentlyContinue).Data
    $busName = (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName 'DEVPKEY_Device_BusReportedDeviceDesc' -ErrorAction SilentlyContinue).Data
    [PSCustomObject]@{
        Name       = $_.FriendlyName
        BusName    = $busName
        Status     = $_.Status
        InstanceId = $_.InstanceId
        Parent     = $parent
    }
} | Format-List
