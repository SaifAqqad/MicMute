# Builds the Microsoft Store package from a NativeAOT publish folder (MicMute.exe, micmute-cli.exe,
# MicMute.AuraHelper.exe): MicMute_<version>_x64.msixbundle in the output folder, and the same bundle
# as an .msixupload (a zip of it), the upload format the Store's command-line tool documents.
# The bundle is unsigned: the Store signs what it publishes. To install it on a test machine, sign
# it with a self-signed certificate whose subject matches the manifest's Publisher.
#
#   ./build-msix.ps1 publish/win-x64 2.0.2 out
param(
    [Parameter(Mandatory)] [string] $PublishDir,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $OutDir
)
$ErrorActionPreference = 'Stop'

# Store versions have four parts and the fourth must be 0, so 2.0.2 becomes 2.0.2.0. A pre-release
# suffix is dropped; those builds are for testing and never go to the Store.
$packageVersion = "$(($Version -split '[-+]')[0]).0"

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe not found: install the Windows SDK.' }
$bin = $makeappx.DirectoryName

function Invoke-Tool([string] $tool) {
    & (Join-Path $bin $tool) @args
    if ($LASTEXITCODE -ne 0) { throw "$tool failed with exit code $LASTEXITCODE" }
}

New-Item -ItemType Directory $OutDir -Force | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$layout = Join-Path $OutDir 'layout'
$single = Join-Path $OutDir 'msix'
Remove-Item $layout, $single -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $layout, $single | Out-Null

Copy-Item (Join-Path $PublishDir '*') $layout -Recurse -Exclude '*.pdb'
Copy-Item (Join-Path $PSScriptRoot 'Assets') $layout -Recurse
$manifest = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'AppxManifest.xml')).Replace('$VERSION$', $packageVersion)
[IO.File]::WriteAllText((Join-Path $layout 'AppxManifest.xml'), $manifest) # UTF-8 without BOM, in any PowerShell

# resources.pri picks the scale and target-size variant of each logo. It's built from a folder with
# only the logos and the manifest, so the app's own files never count as package resources.
$pri = Join-Path $OutDir 'pri'
Remove-Item $pri -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $pri | Out-Null
Copy-Item (Join-Path $layout 'Assets'), (Join-Path $layout 'AppxManifest.xml') $pri -Recurse
Invoke-Tool makepri.exe new /pr $pri /cf (Join-Path $PSScriptRoot 'priconfig.xml') `
    /mn (Join-Path $pri 'AppxManifest.xml') /of (Join-Path $layout 'resources.pri') /o

Invoke-Tool makeappx.exe pack /d $layout /p (Join-Path $single "MicMute_${packageVersion}_x64.msix") /o

# A bundle from the first upload on: once the Store has a bundle, it takes no plain .msix again.
$bundle = Join-Path $OutDir "MicMute_${packageVersion}_x64.msixbundle"
Invoke-Tool makeappx.exe bundle /d $single /p $bundle /bv $packageVersion /o

$upload = [IO.Path]::ChangeExtension($bundle, '.msixupload')
Remove-Item $upload -ErrorAction SilentlyContinue
Compress-Archive $bundle "$upload.zip" -Force
Move-Item "$upload.zip" $upload

Write-Host "Built $bundle and $upload"
