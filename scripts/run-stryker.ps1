# Copyright (c) Erickson Lopez. MIT License.
<#
.SYNOPSIS
    Runs Stryker.NET mutation testing locally across all or selected ecosystem packages.
.DESCRIPTION
    Executes Stryker with package-specific configuration files and designated output directories.
.PARAMETER Package
    Target package to mutate (default: "All"). Accepts any package key or "All".
.PARAMETER MutationLevel
    Mutation level to run (Basic, Standard, Advanced). Default is Standard.
#>

[CmdletBinding()]
param (
    [string]$Package = "All",
    [ValidateSet("Basic", "Standard", "Advanced")]
    [string]$MutationLevel = "Standard"
)

$ErrorActionPreference = "Stop"

$packages = [ordered]@{
    "Core"             = @{ config = "stryker-config.json"; output = "StrykerOutput/core"; testDir = "tests/EricksonLopez.Mediator.Tests" }
    "Generator"        = @{ config = "stryker-generator-config.json"; output = "StrykerOutput/generator"; testDir = "tests/EricksonLopez.Mediator.Generator.Tests" }
    "OpenTelemetry"    = @{ config = "stryker-opentelemetry-config.json"; output = "StrykerOutput/opentelemetry"; testDir = "tests/EricksonLopez.Mediator.OpenTelemetry.Tests" }
    "Validation"       = @{ config = "stryker-validation-config.json"; output = "StrykerOutput/validation"; testDir = "tests/EricksonLopez.Validation.Tests" }
    "Result"           = @{ config = "stryker-result-config.json"; output = "StrykerOutput/result"; testDir = "tests/EricksonLopez.Mediator.Result.Tests" }
    "Testing"          = @{ config = "stryker-testing-config.json"; output = "StrykerOutput/testing"; testDir = "tests/EricksonLopez.Mediator.Testing.Tests" }
    "FluentValidation" = @{ config = "stryker-fluentvalidation-config.json"; output = "StrykerOutput/fluentvalidation"; testDir = "tests/EricksonLopez.Mediator.FluentValidation.Tests" }
    "AspNetCore"       = @{ config = "stryker-aspnetcore-config.json"; output = "StrykerOutput/aspnetcore"; testDir = "tests/EricksonLopez.Mediator.AspNetCore.Tests" }
    "RateLimiting"     = @{ config = "stryker-ratelimiting-config.json"; output = "StrykerOutput/ratelimiting"; testDir = "tests/EricksonLopez.Mediator.RateLimiting.Tests" }
    "Caching"          = @{ config = "stryker-caching-config.json"; output = "StrykerOutput/caching"; testDir = "tests/EricksonLopez.Mediator.Caching.Tests" }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Set-Location $repoRoot

$targets = @()
if ($Package -eq "All") {
    $targets = $packages.Keys
} elseif ($packages.Contains($Package)) {
    $targets = @($Package)
} else {
    Write-Error "Unknown package '$Package'. Available options: $($packages.Keys -join ', '), All"
    exit 1
}

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  STRYKER.NET LOCAL MUTATION TESTING RUNNER       " -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "Target Packages: $($targets -join ', ')"
Write-Host "Mutation Level : $MutationLevel`n"

dotnet tool restore 2>$null
$useLocalTool = ($LASTEXITCODE -eq 0)

$prevStrykerRun = $env:STRYKER_MUTATION_RUN
$env:STRYKER_MUTATION_RUN = "true"
$failed = $false

try {
    foreach ($t in $targets) {
        $entry = $packages[$t]
        $configPath = Join-Path $repoRoot $entry.config
        $outputDir = Join-Path $repoRoot $entry.output
        $testDir = Join-Path $repoRoot $entry.testDir

        if (-not (Test-Path $configPath)) {
            Write-Warning "Configuration file '$($entry.config)' not found. Skipping $t."
            continue
        }

        Write-Host "Running Stryker for $t ($($entry.config))..." -ForegroundColor Yellow
        Push-Location $repoRoot
        try {
            if ($useLocalTool) {
                dotnet tool run dotnet-stryker --config-file $configPath --mutation-level $MutationLevel --output $outputDir
            } else {
                dotnet stryker --config-file $configPath --mutation-level $MutationLevel --output $outputDir
            }
            $strykerExit = $LASTEXITCODE
        } finally {
            Pop-Location
        }
        if ($strykerExit -ne 0) {
            Write-Host "[FAIL] Stryker failed or fell below break threshold for $t" -ForegroundColor Red
            $failed = $true
        } else {
            Write-Host "[OK] $t passed Stryker mutation testing." -ForegroundColor Green
        }
    }
} finally {
    if ($null -eq $prevStrykerRun) {
        Remove-Item Env:STRYKER_MUTATION_RUN -ErrorAction SilentlyContinue
    } else {
        $env:STRYKER_MUTATION_RUN = $prevStrykerRun
    }
}

if ($failed) {
    Write-Host "`nOne or more packages failed the mutation quality gate." -ForegroundColor Red
    exit 1
}

Write-Host "`nAll tested packages passed the Stryker mutation quality gate!" -ForegroundColor Green
exit 0
