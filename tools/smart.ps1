# Runs the smart tool from the engine's sources (no packing or installing):
#   pwsh tools/smart.ps1 verify --game Games/Sample
#   pwsh tools/smart.ps1 verify --game C:\path\to\MyGame   # try unreleased engine changes on a game
# SMARTENGINE_DEV makes it ignore the engine version the game pins.
$ErrorActionPreference = 'Stop'
$cli = Join-Path (Split-Path -Parent $PSScriptRoot) 'Engine/Cli'
$build = & dotnet build $cli -nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) { $build | ForEach-Object { Write-Host $_ }; exit 1 }
$env:SMARTENGINE_DEV = '1'
try { & dotnet (Join-Path $cli 'bin/Debug/net10.0/SmartEngine.Cli.dll') @args }
finally { $env:SMARTENGINE_DEV = $null }
exit $LASTEXITCODE
