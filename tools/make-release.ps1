# Makes the zip for users: FlightGuide-<version>.zip, in artifacts\release, with one folder that has everything in it. It uploads nothing.
# The data files are not in it: users download those on the Data page (FlightGuide.Builds makes them).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$made = "$root\artifacts\release"
$target = "$made\FlightGuide"
$packages = "$env:USERPROFILE\.nuget\packages"
Set-Location $root                                    # dotnet takes its version from the global.json where it runs

# The program links to the source of its commit, so everything in the zip has to be in that commit.
if (git status --porcelain) { throw 'There are changes that are not committed' }
if (Get-Process FlightGuide -ErrorAction SilentlyContinue) { throw 'Close FlightGuide first: only one can run, and the one in the zip is started to check it' }
dotnet test --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Not every test passes' }

# From Directory.Build.props, or from the tag when GitHub makes the release.
$version = dotnet msbuild "$root\src\FlightGuide\FlightGuide.csproj" -getProperty:Version
$zip = "$made\FlightGuide-$version.zip"

# The newest C++ runtime of any Visual Studio on this PC.
$cppFolders = Get-ChildItem "$env:ProgramFiles\Microsoft Visual Studio\*\*\VC\Redist\MSVC\*\x64", "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\VC\Redist\MSVC\*\x64" -Directory -ErrorAction SilentlyContinue |
    Where-Object { Test-Path "$($_.FullName)\Microsoft.VC143.CRT" }
$visualCpp = ($cppFolders | Sort-Object { [version]$_.Parent.Name } | Select-Object -Last 1).FullName
if (-not $visualCpp) { throw 'The C++ runtime was not found: install the C++ build tools of Visual Studio' }

function Publish-Program($project, $folder) {
    dotnet publish "$root\src\$project\$project.csproj" -c Release -r win-x64 --self-contained true -o $folder --nologo -v quiet `
        -p:Portable=true -p:PublishSingleFile=true -p:SatelliteResourceLanguages=en -p:DebugType=none
    if ($LASTEXITCODE -ne 0) { throw "$project was not published" }
}

function Copy-Folder($from, $to) {
    if (-not (Test-Path $from)) { throw "Missing: $from" }
    New-Item -ItemType Directory -Force $to | Out-Null
    Copy-Item "$from\*" $to -Recurse -Force
}

function Get-Packages($project) {
    $assets = Get-Content "$root\src\$project\obj\project.assets.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $assets.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' }
}

# What a package says about itself: "KokoroSharp 0.8.5 | MIT | Lyrcaxis". Its own licence files are copied too.
function Add-PackageLicences($project) {
    foreach ($library in Get-Packages $project) {
        $folder = Join-Path $packages $library.Value.path
        [xml]$about = Get-Content (Get-ChildItem $folder -Filter *.nuspec).FullName -Encoding UTF8
        $facts = $about.package.metadata
        $maker = if ($facts.copyright) { $facts.copyright } else { $facts.authors }
        $licence = if ($facts.license.type -eq 'expression') { $facts.license.'#text' } else { "packages\$($facts.id)" }
        "$($facts.id) $($facts.version) | $licence | $maker"
        foreach ($file in Get-ChildItem $folder -File | Where-Object Name -match '^(licen[sc]e|notice|third-?party-?notices)') {
            New-Item -ItemType Directory -Force "$target\licenses\packages\$($facts.id)" | Out-Null
            Copy-Item $file.FullName "$target\licenses\packages\$($facts.id)\"
        }
    }
}

if (Test-Path $made) { Remove-Item $made -Recurse -Force }
Publish-Program 'FlightGuide' $target
Publish-Program 'FlightGuide.ClaudeTools' "$target\tools"

# What publishing leaves out.
$kokoro = Get-Packages 'FlightGuide' | Where-Object Name -like 'KokoroSharp/*'
Copy-Folder "$packages\$($kokoro.Value.path)\content\voices" "$target\voices"

# What a Windows PC never uses: other systems, IIS and help for programmers.
Get-ChildItem "$target\runtimes" -Directory | Where-Object Name -notin 'win-x64', 'vulkan' | Remove-Item -Recurse -Force
Get-ChildItem "$target\runtimes\vulkan" -Directory | Where-Object Name -ne 'win-x64' | Remove-Item -Recurse -Force
Get-ChildItem $target -Recurse -Include *.pdb, *.xml, web.config, aspnetcorev2_inprocess.dll, *.staticwebassets.endpoints.json | Remove-Item

# The C++ runtime, beside every library that needs it: a library outside the exe's folder does not look beside the exe.
$cpp = 'Microsoft.VC143.CRT\msvcp140.dll', 'Microsoft.VC143.CRT\msvcp140_1.dll', 'Microsoft.VC143.CRT\vcruntime140.dll', 'Microsoft.VC143.CRT\vcruntime140_1.dll', 'Microsoft.VC143.OpenMP\vcomp140.dll'
foreach ($folder in $target, "$target\runtimes\win-x64", "$target\runtimes\vulkan\win-x64", "$target\espeak-ng") {
    $cpp | ForEach-Object { Copy-Item "$visualCpp\$_" $folder }
}

# The texts.
Copy-Folder "$root\packaging\licenses" "$target\licenses"
Add-PackageLicences 'FlightGuide' > "$made\packages.txt"
Add-PackageLicences 'FlightGuide.ClaudeTools' >> "$made\packages.txt"
Get-Content "$made\packages.txt" | Sort-Object -Unique | Set-Content "$target\licenses\packages.txt" -Encoding UTF8
Remove-Item "$made\packages.txt"
Copy-Item "$(Split-Path (Get-Command dotnet).Source)\ThirdPartyNotices.txt" "$target\licenses\packages\dotnet.txt"
Copy-Item "$root\LICENSE" "$target\LICENSE.txt"
Copy-Item "$root\packaging\README.txt" $target

# Windows 11's own tar: Compress-Archive is slow and stops at 2 GB.
& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $made FlightGuide
if ($LASTEXITCODE -ne 0) { throw 'The zip was not made' }

# Does the zip work for a new user? A zip that does not start is removed.
function Test-Starts($exe) {
    $app = Start-Process $exe '--no-window' -PassThru
    try {
        foreach ($second in 1..60) {
            Start-Sleep -Seconds 1
            if ($app.HasExited) { return $false }
            try {
                Invoke-RestMethod 'http://127.0.0.1:47801/api/status' -TimeoutSec 5 | Out-Null
                return $true
            } catch { }                               # the page is not there yet
        }
        return $false
    } finally {
        if (-not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
    }
}

$check = "$made\check"
New-Item -ItemType Directory $check | Out-Null
& "$env:SystemRoot\System32\tar.exe" -x -f $zip -C $check
if ($LASTEXITCODE -ne 0) { throw 'The zip could not be unpacked' }
New-Item -ItemType Directory "$check\FlightGuide\data" | Out-Null       # or it would use the data of this PC, in AppData
$starts = Test-Starts "$check\FlightGuide\FlightGuide.exe"
Remove-Item $check -Recurse -Force
if (-not $starts) {
    Remove-Item $zip
    throw 'FlightGuide from the zip does not start'
}

$files = Get-ChildItem $target -Recurse -File
'{0} files, {1:N0} MB, zip {2:N0} MB: {3}' -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1MB), ((Get-Item $zip).Length / 1MB), $zip
