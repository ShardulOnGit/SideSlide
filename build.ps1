param(
    [switch]$Probe
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw "Could not find the .NET Framework C# compiler (csc.exe)."
}

$dist = Join-Path $root 'dist'
$srcDir = Join-Path $root 'src'
$tests = Join-Path $root 'tests'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$src = Get-ChildItem (Join-Path $srcDir '*.cs') | ForEach-Object { $_.FullName }
$exe = Join-Path $dist 'SideSlide.exe'
$icon = Join-Path $root 'assets\SideSlide.ico'

Write-Host '== Building SideSlide.exe =='
$cscArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
    "/out:$exe",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll', '/r:System.Management.dll'
)
if (Test-Path $icon) { $cscArgs += "/win32icon:$icon" }
$cscArgs += $src
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$size = (Get-Item $exe).Length
Write-Host ("Built {0} ({1:N0} bytes)" -f $exe, $size)

Write-Host ''
Write-Host '== Compiling and running gesture unit tests =='
$unitTestExe = Join-Path $tests 'GestureEngineTests.exe'
& $csc /nologo /target:exe "/out:$unitTestExe" `
    (Join-Path $tests 'GestureEngineTests.cs') `
    (Join-Path $srcDir 'GestureEngine.cs') `
    (Join-Path $srcDir 'TouchContact.cs')
if ($LASTEXITCODE -ne 0) { throw 'Unit test build failed' }
& $unitTestExe
if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed' }

Write-Host ''
Write-Host '== Compiling and running top-strip action picker unit tests =='
$topTestExe = Join-Path $tests 'TopActionEngineTests.exe'
& $csc /nologo /target:exe "/out:$topTestExe" `
    (Join-Path $tests 'TopActionEngineTests.cs') `
    (Join-Path $srcDir 'TopActionEngine.cs') `
    (Join-Path $srcDir 'TouchContact.cs')
if ($LASTEXITCODE -ne 0) { throw 'Top action test build failed' }
& $topTestExe
if ($LASTEXITCODE -ne 0) { throw 'Top action tests failed' }

if ($Probe) {
    Write-Host ''
    Write-Host '== Integration probe (changes and restores real volume/brightness briefly) =='
    $probeExe = Join-Path $tests 'IntegrationProbe.exe'
    & $csc /nologo /target:exe "/out:$probeExe" `
        '/r:System.dll' '/r:System.Core.dll' '/r:System.Windows.Forms.dll' '/r:System.Drawing.dll' '/r:System.Management.dll' `
        (Join-Path $tests 'IntegrationProbe.cs') `
        (Join-Path $srcDir 'GestureController.cs') `
        (Join-Path $srcDir 'GestureEngine.cs') `
        (Join-Path $srcDir 'TopActionEngine.cs') `
        (Join-Path $srcDir 'QuickActions.cs') `
        (Join-Path $srcDir 'MicrophoneController.cs') `
        (Join-Path $srcDir 'TouchContact.cs') `
        (Join-Path $srcDir 'OsdForm.cs') `
        (Join-Path $srcDir 'VolumeController.cs') `
        (Join-Path $srcDir 'BrightnessController.cs') `
        (Join-Path $srcDir 'Log.cs') `
        (Join-Path $srcDir 'NativeMethods.cs') `
        (Join-Path $srcDir 'AppConfig.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Integration probe build failed' }
    & $probeExe
    if ($LASTEXITCODE -ne 0) { throw 'Integration probe failed' }
}

Write-Host ''
Write-Host 'Build and checks completed.'
