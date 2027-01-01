<#
.SYNOPSIS
    Installs SideSlide - Touchpad edge sliders for brightness and volume.

.DESCRIPTION
    Downloads the latest SideSlide release from GitHub, optionally creates
    a Start Menu shortcut, and configures auto-start at login.

    This script is ASCII-only so it works in Windows PowerShell 5.1 when
    fetched with Invoke-RestMethod (which does not add a UTF-8 BOM).

.NOTES
    Requires Windows 10/11 with a Precision Touchpad.
    Runs entirely in user space - no administrator rights needed.

.EXAMPLE
    # Interactive install
    powershell -ExecutionPolicy Bypass -File install-windows.ps1

.EXAMPLE
    # Silent install with auto-start and Start Menu shortcut
    powershell -ExecutionPolicy Bypass -File install-windows.ps1 -AutoStart -CreateShortcut -NoPrompt

.EXAMPLE
    # Install to a custom folder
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
function Write-Success { param([string]$msg) Write-Host "[ok] $msg" -ForegroundColor Green }
function Write-WarningMsg { param([string]$msg) Write-Host "[!]  $msg" -ForegroundColor Yellow }
function Write-ErrorMsg { param([string]$msg) Write-Host "[x]  $msg" -ForegroundColor Red }
function Write-Info { param([string]$msg) Write-Host "     $msg" }

function Confirm-Action {
    param([string]$Message, [switch]$DefaultYes)
    if ($NoPrompt) { return $DefaultYes.IsPresent }
    if ([Console]::IsInputRedirected) { return $DefaultYes.IsPresent }
    $prompt = if ($DefaultYes) { "$Message [Y/n] " } else { "$Message [y/N] " }
    $choice = Read-Host -Prompt $prompt
    if ([string]::IsNullOrWhiteSpace($choice)) { return $DefaultYes.IsPresent }
    return $choice -match '^[yY]'
}

# --- Main ------------------------------------------------------------------

Write-Header "SideSlide Installer"
Write-Info "Touchpad edge sliders for brightness and volume, plus a quick-action picker"
Write-Info "GitHub: https://github.com/ShardulOnGit/SideSlide"
Write-Info ""

# Check Windows version
if (-not ([Environment]::OSVersion.Version.Major -ge 10)) {
    Write-ErrorMsg "Windows 10 or later is required."
    exit 1
}

# Check if already installed
$exePath = Join-Path $InstallDir "SideSlide.exe"
if (Test-Path $exePath) {
    $running = Get-Process -Name SideSlide -ErrorAction SilentlyContinue
    if ($running) {
        Write-WarningMsg "SideSlide is currently running; stopping it before install."
        $running | Stop-Process -Force
        Start-Sleep -Milliseconds 500
    }
    if (-not $Force) {
        Write-WarningMsg "SideSlide is already installed at: $exePath"
        if (-not (Confirm-Action "Reinstall?" -DefaultYes)) {
            Write-Info "Nothing to do."
            exit 0
        }
    }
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

# Fetch release info
Write-Header "Downloading latest release"
$apiUrl = "https://api.github.com/repos/ShardulOnGit/SideSlide/releases/latest"
try {
    $release = Invoke-RestMethod -Uri $apiUrl -Headers @{ "Accept" = "application/vnd.github.v3+json"; "User-Agent" = "SideSlide-Installer" }
    $asset = $release.assets | Where-Object { $_.name -eq "SideSlide.exe" } | Select-Object -First 1
    if (-not $asset) {
        Write-ErrorMsg "No SideSlide.exe asset found in the latest release."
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

# Download
$tmpFile = Join-Path $env:TEMP "SideSlide-download.exe"
try {
    Write-Info "Downloading..."
    Invoke-WebRequest -Uri $downloadUrl -OutFile $tmpFile -UseBasicParsing
    if (-not (Test-Path $tmpFile) -or (Get-Item $tmpFile).Length -lt 1024) {
        Write-ErrorMsg "Downloaded file is missing or too small."
        exit 1
    }
    Copy-Item -Path $tmpFile -Destination $exePath -Force
    Remove-Item -Path $tmpFile -Force -ErrorAction SilentlyContinue
    Write-Success "Installed to: $exePath"
}
catch {
    Write-ErrorMsg "Download failed: $_"
    exit 1
}

# Optionally verify against the GitHub-published SHA-256 digest
if ($asset.digest -and $asset.digest -match '^sha256:([0-9a-fA-F]+)$') {
    $expected = $Matches[1].ToLowerInvariant()
    $actual = (Get-FileHash -Path $exePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $expected) {
        Write-ErrorMsg "SHA-256 mismatch! Expected $expected, got $actual"
        Remove-Item -Path $exePath -Force -ErrorAction SilentlyContinue
        exit 1
    }
    Write-Success "SHA-256 verified: $actual"
}
else {
    $sha256 = (Get-FileHash -Path $exePath -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Info "SHA-256: $sha256"
}

# Start Menu shortcut
if ($CreateShortcut -or (Confirm-Action "Create Start Menu shortcut?" -DefaultYes)) {
    $startMenu = [Environment]::GetFolderPath('StartMenu')
    $shortcutDir = Join-Path $startMenu "Programs\SideSlide"
    if (-not (Test-Path $shortcutDir)) {
        New-Item -ItemType Directory -Path $shortcutDir -Force | Out-Null
    }
    $shortcutPath = Join-Path $shortcutDir "SideSlide.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.Description = "SideSlide - Touchpad edge sliders for brightness and volume"
    $shortcut.Save()
    Write-Success "Start Menu shortcut created: $shortcutPath"
}

# Auto-start at login
if ($AutoStart -or (Confirm-Action "Enable auto-start at login?" -DefaultYes)) {
    $runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    if (-not (Test-Path $runKey)) {
        New-Item -Path $runKey -Force | Out-Null
    }
    Set-ItemProperty -Path $runKey -Name "SideSlide" -Value "`"$exePath`" --background" -Force
    Write-Success "Auto-start enabled (starts minimized to the system tray)"
}

# Launch now
if (Confirm-Action "Run SideSlide now?" -DefaultYes) {
    Write-Info "Starting SideSlide..."
    Start-Process -FilePath $exePath -ArgumentList "--background" -WorkingDirectory $InstallDir
    Write-Success "SideSlide is running in the system tray"
}

# Summary
Write-Header "Installation Complete"
Write-Info "Installed to: $exePath"
Write-Info "Version:      $version"
Write-Info ""
Write-Info "Usage:"
Write-Info "  - Left edge (vertical):   Brightness"
Write-Info "  - Right edge (vertical):  Volume"
Write-Info "  - Top strip (horizontal): Action picker (5 slots)"
Write-Info "  - Global hotkey:          Ctrl+Alt+S (opens Settings)"
Write-Info ""
Write-Info "Manage:"
Write-Info "  - Right-click the tray icon for Settings / Reload / Exit"
Write-Info "  - Settings file: $env:LOCALAPPDATA\SideSlide\settings.ini"
Write-Info "  - Uninstall: run uninstall.ps1 from the repository, then delete: $InstallDir"
Write-Info ""
Write-Host "Done." -ForegroundColor Green
