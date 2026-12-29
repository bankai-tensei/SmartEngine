# Publishes the engine as the .NET tool package SmartEngine.Tool to a folder feed on this computer:
#   pwsh tools/pack.ps1
# The version is <Version> in Directory.Build.props. A published version is never overwritten: games pin it, and
# NuGet caches it.
param([string]$Feed)
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
if (-not $Feed) { $Feed = Join-Path ($env:SMARTENGINE_HOME ? $env:SMARTENGINE_HOME : (Join-Path $env:LOCALAPPDATA 'SmartEngine')) 'feed' }
$version = ([xml](Get-Content (Join-Path $Root 'Directory.Build.props') -Raw)).SelectSingleNode('//Version').InnerText
if (Test-Path (Join-Path $Feed "SmartEngine.Tool.$version.nupkg")) {
    throw "SmartEngine.Tool $version is already published in $Feed. Bump <Version> in Directory.Build.props."
}
New-Item -ItemType Directory -Force $Feed | Out-Null
dotnet pack (Join-Path $Root 'Engine/Cli') -c Release -o $Feed -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet pack failed' }
Write-Host "Published SmartEngine.Tool $version to $Feed"
Write-Host "First install:   dotnet tool install -g SmartEngine.Tool --add-source `"$Feed`""
Write-Host "Update a game:   dotnet tool update SmartEngine.Tool   (in the game's folder)"
