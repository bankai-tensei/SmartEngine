# Verifies the engine itself. Run after every change to the engine:
#   pwsh tools/verify.ps1
# In parallel: engine tests, smart verify on every game in Games/, smart new + verify on a throwaway game from each
# template (so they cannot rot), and the checks of sound, menu, water and shaders inside Godot (Engine/Tests/RuntimeCheck). Exits 1 if any of them fails. Screenshots: Games/*/out/verify/*.png
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$Root = Split-Path -Parent $PSScriptRoot
$watch = [System.Diagnostics.Stopwatch]::StartNew()

$build = & dotnet build (Join-Path $Root 'SmartEngine.sln') -nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) { $build | ForEach-Object { Write-Host $_ }; Write-Host 'FAIL build'; exit 1 }

$env:SMARTENGINE_DEV = '1'
$smart = Join-Path $Root 'Engine/Cli/bin/Debug/net10.0/SmartEngine.Cli.dll'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) "smartengine-verify-$PID"
New-Item -ItemType Directory $temp | Out-Null
try {
    $jobs = [ordered]@{
        'engine tests' = { dotnet test (Join-Path $using:Root 'Engine/Tests') --no-build -nologo; $LASTEXITCODE }
        'template game' = {
            Set-Location $using:temp
            dotnet $using:smart new Probe
            Copy-Item (Join-Path $using:Root 'Engine/Tests/models') Probe/models -Recurse
            # Its screenshots are deleted below, so do not list them.
            if ($LASTEXITCODE -eq 0) { dotnet $using:smart verify --game Probe | Where-Object { $_ -notmatch 'Screenshots:|\.png$' } }
            if ($LASTEXITCODE -eq 0) { dotnet $using:smart models --game Probe | Where-Object { $_ -notmatch 'Previews:|\.png' } }
            $LASTEXITCODE
        }
        '3D template game' = {
            Set-Location $using:temp
            dotnet $using:smart new Probe3D --3d
            if ($LASTEXITCODE -eq 0) { dotnet $using:smart verify --game Probe3D | Where-Object { $_ -notmatch 'Screenshots:|\.png$' } }
            if ($LASTEXITCODE -eq 0) { dotnet $using:smart film jump --from 0.5 --to 1.5 --game Probe3D | Where-Object { $_ -notmatch 'Film:|\.png|\.html' } }
            $LASTEXITCODE
        }
        'sound and menu' = {
            # Copied, because everything generated stays out of Engine/.
            Copy-Item (Join-Path $using:Root 'Engine/Tests/RuntimeCheck') $using:temp -Recurse
            dotnet $using:smart verify --game (Join-Path $using:temp 'RuntimeCheck') | Where-Object { $_ -notmatch 'Screenshots:|\.png$' }
            if ($LASTEXITCODE -eq 0) { dotnet $using:smart shaders --game (Join-Path $using:temp 'RuntimeCheck') | Where-Object { $_ -notmatch 'Previews:|\.png' } }
            $LASTEXITCODE
        }
    }
    $large = [Threading.SemaphoreSlim]::new(1)
    foreach ($game in Get-ChildItem (Join-Path $Root 'Games') -Directory) {
        $path = $game.FullName
        # A game with views.json is also photographed from the first of them: covers smart photo.
        $views = Join-Path $path 'assets/data/views.json'
        $photo = (Test-Path $views) ? "if (`$LASTEXITCODE -eq 0) { dotnet `$using:smart photo $((Get-Content $views -Raw | ConvertFrom-Json)[0].name) --game '$path' };" : ''
        # These also fill the memory of the graphics card: one after the other.
        $jobs["Games/$($game.Name)"] = if ($photo) {
            [scriptblock]::Create("(`$using:large).Wait(); try { dotnet `$using:smart verify --game '$path'; $photo `$LASTEXITCODE } finally { [void](`$using:large).Release() }")
        } else { [scriptblock]::Create("dotnet `$using:smart verify --game '$path'; `$LASTEXITCODE") }
    }
    # Each of these runs several Godots. All at once they use up 16 GB of memory, and then Godot crashes at random
    # (exit -1073741819).
    $running = foreach ($name in $jobs.Keys) { Start-ThreadJob -Name $name -ScriptBlock $jobs[$name] -ThrottleLimit 3 }
    $failed = @()
    foreach ($job in $running) {
        $out = @($job | Receive-Job -Wait -ErrorAction Continue)
        Write-Host "=== $($job.Name)"
        $out | Select-Object -SkipLast 1 | ForEach-Object { Write-Host $_ }
        if ($out.Count -eq 0 -or $out[-1] -ne 0) { $failed += $job.Name }
    }
} finally {
    $env:SMARTENGINE_DEV = $null
    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
}
$seconds = $watch.Elapsed.TotalSeconds.ToString('0.0')
if ($failed) { Write-Host "FAIL in ${seconds}s: $($failed -join ', ')"; exit 1 }
Write-Host "PASS in ${seconds}s"
