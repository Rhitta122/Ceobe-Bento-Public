#requires -Version 7.0
# SPDX-License-Identifier: AGPL-3.0-only
# Copyright (C) 2026 时夜
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet build -c Release --nologo --disable-build-servers -p:UseSharedCompilation=false -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    $dll = 'bin/Release/net10.0/Bento.Strategy.dll'
    dotnet $dll --test
    if ($LASTEXITCODE -ne 0) { throw 'Self-tests failed' }
    $routes = @(Get-Content -LiteralPath samples/routes.jsonl -Encoding utf8 | dotnet $dll | ConvertFrom-Json)
    if ($LASTEXITCODE -ne 0 -or $routes.Count -ne 6) { throw 'Route input' }
    if ($routes[0].advice.Best.Steps[0].To -ne 4 -or $routes[1].advice.Best.Steps[0].To -ne 1 -or
        $routes[1].advice.Best.EndEnergy -ne 0 -or $routes[2].advice.Best.End -ne 'Unknown' -or
        $routes[3].advice.Best.Steps[0].To -ne 1 -or $routes[3].advice.Best.Steps[1].Via -ne 'Seat' -or
        $routes[4].advice.Best.ReachesExit -or $routes[5].advice.Best.Targets -ne 1) { throw 'Route semantics' }
    $jobs = @(Get-Content -LiteralPath samples/jobs.jsonl -Encoding utf8 | dotnet $dll --roster | ConvertFrom-Json)
    if ($LASTEXITCODE -ne 0 -or $jobs.Count -ne 4) { throw 'Team input' }
    if ($jobs[0].ranking[0].Bid.Member.Id -ne 'View' -or $jobs[1].ranking[0].Bid.Member.Id -ne 'Aid' -or
        $jobs[2].ranking[0].Status -ne 'Verify' -or $jobs[3].temporary.Left -ne 1) { throw 'Team semantics' }
    Write-Output 'OK: 6 routes, 4 rosters'
} finally {
    Pop-Location
}
