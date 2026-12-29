# Stops SideSlide, removes its per-user auto-start entry, settings and logs.
# The program files stay where they are; delete the SideSlide folder to remove them too.
$ErrorActionPreference = 'SilentlyContinue'

Get-Process SideSlide | Stop-Process -Force
Start-Sleep -Milliseconds 500

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (Get-ItemProperty -Path $runKey -Name SideSlide) {
    Remove-ItemProperty -Path $runKey -Name SideSlide
    Write-Host 'Removed auto-start entry.'
}

$data = Join-Path $env:LOCALAPPDATA 'SideSlide'
if (Test-Path $data) {
    Remove-Item -Path $data -Recurse -Force
    Write-Host "Removed $data"
}

Write-Host 'SideSlide has been stopped and removed from startup.'
