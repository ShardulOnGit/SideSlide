<#PSScriptInfo
.VERSION 1.0.0
.GUID 8f3e7b2a-4c1d-4e8f-9a2b-6d7e5f4c3b2a
.AUTHOR Shardul Kolekar
.COMPANYNAME SideSlide
.COPYRIGHT (c) 2024 Shardul Kolekar. All rights reserved.
.TAGS SideSlide, Touchpad, Brightness, Volume, Gestures
.LICENSEURI https://github.com/ShardulOnGit/SideSlide/blob/main/LICENSE
.PROJECTURI https://github.com/ShardulOnGit/SideSlide
.ICONURI https://raw.githubusercontent.com/ShardulOnGit/SideSlide/main/assets/SideSlide.ico
#>

<#
.SYNOPSIS
    Installs SideSlide - Touchpad edge sliders for brightness and volume

.DESCRIPTION
    Downloads the latest SideSlide release from GitHub, optionally creates
    a Start Menu shortcut, and configures auto-start.

.NOTES
    Requires Windows 10/11 with a Precision Touchpad.
    Runs entirely in user space - no administrator rights needed.

.EXAMPLE
    # Interactive install with prompts
    powershell -ExecutionPolicy Bypass -File install-windows.ps1

.EXAMPLE
    # Silent install with auto-start
    powershell -ExecutionPolicy Bypass -File install-windows.ps1 -AutoStart -NoPrompt

.EXAMPLE
    # Install to custom location
    powershell -ExecutionPolicy Bypass -File install-windows.ps1 -InstallDir "C:\Tools\SideSlide"
#>

[CmdletBinding()]
param(
    [Parameter()]
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\SideSlide",

    [Parameter()]
    [switch]$AutoStart,

    [Parameter()]
    [switch]$CreateShortcut,

    [Parameter()]
    [switch]$NoPrompt,

    [Parameter()]
    [switch]$Force
)

# --- Helpers ---------------------------------------------------------------

function Write-Header { param([string]$msg) Write-Host "`n=== $msg ===" -ForegroundColor Cyan }
function Write-Success { param([string]$msg) Write-Host "✓ $msg" -ForegroundColor Green }
function Write-WarningMsg { param([string]$msg) Write-Host "⚠ $msg" -ForegroundColor Yellow }
function Write-ErrorMsg { param([string]$msg) Write-Host "✗ $msg" -ForegroundColor Red }
function Write-Info { param([string]$msg) Write-Host "  $msg" }

function Confirm-Action {
    param([string]$Message, [switch]$DefaultYes)
    if ($NoPrompt) { return $DefaultYes.IsPresent }
    $prompt = if ($DefaultYes) { "$Message [Y/n] " } else { "$Message [y/N] " }
    $choice = Read-Host -Prompt $prompt
    return $choice -match '^[yY]'
}

# --- Main ------------------------------------------------------------------

Write-Header "SideSlide Installer"
Write-Info "Touchpad edge sliders for brightness & volume + action picker"
Write-Info "GitHub: https://github.com/ShardulOnGit/SideSlide"
Write-Info ""

# Check OS
if (-not ([Environment]::OSVersion.Version.Major -ge 10)) {
    Write-ErrorMsg "Windows 10 or later required."
    exit 1
}

# Check if already installed
$exePath = Join-Path $InstallDir "SideSlide.exe"
if (Test-Path $exePath -and -not $Force) {
    Write-WarningMsg "SideSlide already installed at: $exePath"
    if (-not (Confirm-Action "Reinstall?")) { exit 0 }
}

# Create install directory
if (-not (Test-Path $InstallDir)) {
    try {
        New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
        Write-Success "Created install directory: $InstallDir"
    }
    catch {
        Write-ErrorMsg "Failed to create directory: $_"
        exit 1
    }
}

# Download latest release
Write-Header "Downloading latest release..."
$apiUrl = "https://api.github.com/repos/ShardulOnGit/SideSlide/releases/latest"
try {
    $release = Invoke-RestMethod -Uri $apiUrl -Headers @{ "Accept" = "application/vnd.github.v3+json" }
    $asset = $release.assets | Where-Object { $_.name -eq "SideSlide.exe" } | Select-Object -First 1
    if (-not $asset) {
        Write-ErrorMsg "No SideSlide.exe asset found in latest release"
        exit 1
    }
    $downloadUrl = $asset.browser_download_url
    $version = $release.tag_name
    Write-Info "Version: $version"
    Write-Info "Size: $([math]::Round($asset.size / 1KB)) KB"
}
catch {
    Write-ErrorMsg "Failed to fetch release info: $_"
    exit 1
}

# Download with progress
try {
    Write-Info "Downloading..."
    Invoke-WebRequest -Uri $downloadUrl -OutFile $exePath -UseBasicParsing
    Write-Success "Downloaded to: $exePath"
}
catch {
    Write-ErrorMsg "Download failed: $_"
    exit 1
}

# Verify download
$sha256 = (Get-FileHash $exePath -Algorithm SHA256).Hash.ToLower()
Write-Info "SHA-256: $sha256"

# Create Start Menu shortcut
if ($CreateShortcut -or (Confirm-Action "Create Start Menu shortcut?" -DefaultYes)) {
    $startMenu = [Environment]::GetFolderPath('StartMenu')
    $shortcutDir = Join-Path $startMenu "Programs\SideSlide"
    if (-not (Test-Path $shortcutDir)) { New-Item -ItemType Directory -Path $shortcutDir -Force | Out-Null }
    $shortcutPath = Join-Path $shortcutDir "SideSlide.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.Description = "SideSlide - Touchpad edge sliders for brightness and volume"
    $shortcut.Save()
    Write-Success "Start Menu shortcut created"
}

# Configure auto-start
if ($AutoStart -or (Confirm-Action "Enable auto-start at login?" -DefaultYes)) {
    $regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    Set-ItemProperty -Path $regPath -Name "SideSlide" -Value "`"$exePath`" --background" -Force
    Write-Success "Auto-start enabled (runs minimized to tray)"
}

# Offer to run now
if (Confirm-Action "Run SideSlide now?" -DefaultYes) {
    Write-Info "Starting SideSlide..."
    Start-Process -FilePath $exePath -ArgumentList "--background" -WorkingDirectory $InstallDir
    Write-Success "SideSlide is running in the system tray"
}

# Summary
Write-Header "Installation Complete"
Write-Info "Installed to: $exePath"
Write-Info "Version: $version"
Write-Info ""
Write-Info "Usage:"
Write-Info "  • Right edge (vertical) → Volume"
Write-Info "  • Left edge (vertical) → Brightness"
Write-Info "  • Top strip (horizontal) → Action picker (5 slots)"
Write-Info "  • Global hotkey: Ctrl+Alt+S (opens Settings)"
Write-Info ""
Write-Info "Manage:"
Write-Info "  • Right-click tray icon → Settings / Reload / Exit"
Write-Info "  • Settings file: $env:LOCALAPPDATA\SideSlide\settings.ini"
Write-Info "  • Uninstall: Run this script with -Force or delete folder: $InstallDir"
Write-Info ""
Write-Host "Enjoy! 🎉" -ForegroundColor Green