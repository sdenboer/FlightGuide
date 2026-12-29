# Builds the two toolbar addons, FG Map and FG Subs, with the MSFS 2024 SDK into src\ToolbarPanel\Built, and puts them in the sim's Community folder.
# Commit Built: it is what FlightGuide ships, and what its Settings page installs without an SDK. Close the sim first; the addons are there at
# its next start.
#   powershell -ExecutionPolicy Bypass -File tools\install-panel.ps1              (in the root of the repository)
#   powershell -ExecutionPolicy Bypass -File tools\install-panel.ps1 -BuildOnly
param(
    [string]$Sdk = 'C:\MSFS 2024 SDK',
    [string]$Community = "$env:APPDATA\Microsoft Flight Simulator 2024\Packages\Community",
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
if (Get-Process FlightSimulator2024 -ErrorAction SilentlyContinue) { throw 'Close Microsoft Flight Simulator 2024 first: the SDK uses it to build.' }

$addons = 'flightguide-toolbar-panel', 'flightguide-toolbar-subtitles'
$project = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\ToolbarPanel'
$packages = Join-Path $project 'Packages'
if (Test-Path $packages) { Remove-Item $packages -Recurse -Force }          # otherwise a failed build would leave the previous one here
& (Join-Path $Sdk 'Tools\bin\fspackagetool.exe') (Join-Path $project 'flightguide-toolbar-panel.xml') -nopause
foreach ($addon in $addons) {
    $package = Join-Path $packages $addon
    if (-not (Test-Path (Join-Path $package "InGamePanels\$addon.spb"))) { throw "The SDK did not build $addon." }
    # The sim only loads the files that layout.json lists, and the SDK does not write it for these packages.
    $files = Get-ChildItem $package -Recurse -File | Where-Object { $_.Name -notin 'layout.json', 'manifest.json' } | ForEach-Object {
        [ordered]@{ path = $_.FullName.Substring($package.Length + 1).Replace('\', '/'); size = $_.Length; date = $_.LastWriteTimeUtc.ToFileTimeUtc() }
    }
    [IO.File]::WriteAllText((Join-Path $package 'layout.json'), (ConvertTo-Json @{ content = @($files) } -Depth 3))      # without a byte order mark
}

$built = Join-Path $project 'Built'
if (Test-Path $built) { Remove-Item $built -Recurse -Force }
Copy-Item $packages $built -Recurse
Write-Host "Built: $built"
if ($BuildOnly) { return }

foreach ($addon in $addons) {
    $installed = Join-Path $Community $addon
    if (Test-Path $installed) { Remove-Item $installed -Recurse -Force }
    Copy-Item (Join-Path $built $addon) $Community -Recurse
    Write-Host "Installed: $installed"
}
