# Makes the copies that you and Claude Desktop start:
#   artifacts\publish\FlightGuide.exe                    the app
#   artifacts\publish\tools\FlightGuide.ClaudeTools.exe  Claude Desktop's tools (guide_book, look, find)
# Builds and tests use bin\, so they never clash with a FlightGuide that is running from here.
# Run it again after a change you want to fly with:   powershell -ExecutionPolicy Bypass -File tools\publish.ps1   (in the root of the repository)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$published = Join-Path $root 'artifacts\publish'

# Only the programs that run from artifacts\publish are stopped (Claude Desktop starts its tools again when it needs them).
$running = Get-Process FlightGuide, FlightGuide.ClaudeTools -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($published, 'OrdinalIgnoreCase') }
if ($running) {
    Write-Host "Stopping the published programs ($($running.Count) process(es))..."
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

dotnet publish (Join-Path $root 'src\FlightGuide\FlightGuide.csproj') -c Release -o $published --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet publish (Join-Path $root 'src\FlightGuide.ClaudeTools\FlightGuide.ClaudeTools.csproj') -c Release -o (Join-Path $published 'tools') --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ""
Write-Host "Published: $published\FlightGuide.exe"
Write-Host "Claude Desktop's command: $published\tools\FlightGuide.ClaudeTools.exe"

# Kokoro's voice files (voices\*.npy) are not always carried over by publish; the tour guide cannot speak without them.
$voices = Join-Path $published 'voices'
if (-not (Test-Path (Join-Path $voices 'bm_george.npy'))) {
    $built = Get-ChildItem (Join-Path $root 'src\FlightGuide\bin') -Directory -Recurse -Filter voices | Select-Object -First 1
    if ($built) { Copy-Item $built.FullName $voices -Recurse -Force; Write-Host "Copied Kokoro voices from $($built.FullName)" }
    else { Write-Warning "Kokoro voices folder not found: build FlightGuide once, then run publish.ps1 again." }
}
