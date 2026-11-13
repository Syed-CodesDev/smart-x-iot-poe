param([switch]$RunBenchmarks)
# Run in the ORIGINAL Git clone after copying in the reviewed final files.
# This script does not invent commits, force push, or publish anything.
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
Push-Location $projectRoot
try {
    git rev-parse --show-toplevel | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Run this in your original Git clone.' }
    Write-Host 'Commit your reviewed source and report changes before exporting history.'
    $history = git log --date=short '--pretty=%h %ad %s'
    if ($LASTEXITCODE -ne 0) { throw 'git log failed.' }
    [System.IO.File]::WriteAllLines((Join-Path $projectRoot 'docs/evidence/git-history.txt'), $history, [System.Text.UTF8Encoding]::new($false))
    if ($RunBenchmarks) {
        dotnet run -c Release --project scripts/Benchmarks -- docs/evidence/benchmarks.json
        if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed.' }
        Write-Host 'Refresh report benchmark tables before the final checksum pass.'
    }
    $null = Get-Content docs/evidence/benchmarks.json -Raw | ConvertFrom-Json
    node scripts/checksums.mjs
    if ($LASTEXITCODE -ne 0) { throw 'Checksum generation failed.' }
    node scripts/checksums.mjs --verify
    if ($LASTEXITCODE -ne 0) { throw 'Checksum verification failed.' }
    Write-Host 'Evidence exported. Commit it and push normally, then inspect the new CI run.'

} finally { Pop-Location }
