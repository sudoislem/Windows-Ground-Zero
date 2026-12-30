#requires -Version 5.1
<#
.SYNOPSIS
    Builds Ground Zero into a single, dependency-free native Windows executable.
.DESCRIPTION
    Uses the C# compiler and WPF assemblies that ship with Windows (.NET Framework 4.8).
    No SDK, NuGet packages or internet connection are required.
#>
param(
    [switch]$Run,
    [switch]$Debug
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'The .NET Framework 4.x C# compiler (csc.exe) was not found.' }

$wpf = Join-Path (Split-Path $csc) 'WPF'
if (-not (Test-Path (Join-Path $wpf 'PresentationFramework.dll'))) {
    throw "WPF assemblies were not found next to $csc."
}

if (-not (Test-Path (Join-Path $root 'assets\groundzero.ico'))) {
    Write-Host 'Generating application icon...' -ForegroundColor DarkGray
    python (Join-Path $root 'tools\make_icon.py')
}

$outDir = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outExe = Join-Path $outDir 'GroundZero.exe'

$sources = @()
$sources += Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }

# Loose XAML is embedded and parsed at startup. This keeps the build SDK-free while
# still giving us a fully native WPF front end.
$resources = @(
    'src\Theme.xaml,GroundZero.Theme.xaml',
    'src\ColorsLight.xaml,GroundZero.ColorsLight.xaml',
    'src\ColorsDark.xaml,GroundZero.ColorsDark.xaml',
    'src\MainWindow.xaml,GroundZero.MainWindow.xaml',
    'src\Pages\ConfigurePage.xaml,GroundZero.Pages.ConfigurePage.xaml',
    'src\Pages\AppsPage.xaml,GroundZero.Pages.AppsPage.xaml',
    'src\Pages\ActivatePage.xaml,GroundZero.Pages.ActivatePage.xaml',
    'src\Pages\StartupPage.xaml,GroundZero.Pages.StartupPage.xaml',
    'src\Pages\RestorePage.xaml,GroundZero.Pages.RestorePage.xaml',
    'src\Pages\ActivityPage.xaml,GroundZero.Pages.ActivityPage.xaml',
    'src\Pages\AboutPage.xaml,GroundZero.Pages.AboutPage.xaml'
)
foreach ($r in $resources) {
    $path = Join-Path $root ($r.Split(',')[0])
    if (-not (Test-Path $path)) { throw "Missing resource: $path" }
    $sources += ('/resource:' + (Join-Path $root $r))
}

# App logos for the Apps page (one PNG per app, embedded as GroundZero.Icons.<file>).
$iconDir = Join-Path $root 'assets\icons'
if (Test-Path $iconDir) {
    foreach ($icon in Get-ChildItem $iconDir -Filter '*.png' | Sort-Object Name) {
        $sources += ('/resource:' + $icon.FullName + ',GroundZero.Icons.' + $icon.Name)
    }
}

$refs = @(
    'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Drawing.dll',
    'System.Management.dll', 'System.ServiceProcess.dll', 'System.Web.Extensions.dll',
    'System.Xml.dll', 'System.Xml.Linq.dll', 'Microsoft.CSharp.dll'
) | ForEach-Object { '/r:' + $_ }
$refs += @(
    (Join-Path $wpf 'PresentationFramework.dll'),
    (Join-Path $wpf 'PresentationCore.dll'),
    (Join-Path $wpf 'WindowsBase.dll'),
    (Join-Path $wpf 'System.Windows.Presentation.dll'),
    (Join-Path $wpf 'UIAutomationProvider.dll'),
    (Join-Path $wpf 'UIAutomationTypes.dll')
) | ForEach-Object { '/r:' + $_ }

$argsList = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+',
    ('/out:' + $outExe),
    ('/win32icon:' + (Join-Path $root 'assets\groundzero.ico')),
    ('/win32manifest:' + (Join-Path $root 'src\app.manifest')),
    '/nowarn:0618,1591,0162,0168'
)
if (-not $Debug) { $argsList += '/debug-'; $argsList += '/define:RELEASE' } else { $argsList += '/debug+'; $argsList += '/define:DEBUG' }
$argsList += $refs
$argsList += $sources

Write-Host 'Compiling Ground Zero...' -ForegroundColor Cyan
$output = & $csc @argsList 2>&1
if ($LASTEXITCODE -ne 0) {
    $output | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    throw "Build failed with exit code $LASTEXITCODE"
}
$output | Where-Object { $_ -match 'warning' } | Select-Object -First 12 | ForEach-Object { Write-Host $_ -ForegroundColor DarkYellow }

$exe = Get-Item $outExe
Write-Host ("Built {0}  ({1:N0} KB)" -f $exe.FullName, ($exe.Length / 1KB)) -ForegroundColor Green
if ($Run) { Start-Process $exe }
