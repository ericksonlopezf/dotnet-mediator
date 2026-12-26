# Copyright (c) Erickson Lopez. MIT License.
# Full Regression Test Runner for dotnet-mediator Ecosystem
# Enforces 100% test pass rate across the solution test suites.

[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Framework = "net10.0"
)

$ErrorActionPreference = "Stop"

# Ensure .NET 10 SDK environment prefix invariant
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
Set-Location $repoRoot

Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host " Starting Full Regression Suite: Solution" -ForegroundColor Cyan
Write-Host " .NET Root: $env:DOTNET_ROOT" -ForegroundColor Gray
Write-Host " Framework: $Framework | Configuration: $Configuration" -ForegroundColor Gray
Write-Host "=================================================================" -ForegroundColor Cyan

$failedSuites = [System.Collections.Generic.List[string]]::new()
$passedSuites = [System.Collections.Generic.List[string]]::new()

# Execute primary solution test suite
Write-Host "`n[1/1] Executing Primary Solution Test Suite (EricksonLopez.Mediator.slnx)..." -ForegroundColor Yellow
$swSolution = [System.Diagnostics.Stopwatch]::StartNew()
dotnet test EricksonLopez.Mediator.slnx -f $Framework -c $Configuration --nologo
$slnExitCode = $LASTEXITCODE
$swSolution.Stop()

if ($slnExitCode -eq 0) {
    Write-Host "  -> Primary Solution Suite PASSED in $($swSolution.Elapsed.TotalSeconds.ToString('F1'))s" -ForegroundColor Green
    $passedSuites.Add("EricksonLopez.Mediator.slnx")
} else {
    Write-Host "  -> Primary Solution Suite FAILED (exit code: $slnExitCode)" -ForegroundColor Red
    $failedSuites.Add("EricksonLopez.Mediator.slnx")
}

# Summary Report
Write-Host "`n=================================================================" -ForegroundColor Cyan
Write-Host " Full Regression Test Summary" -ForegroundColor Cyan
Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host " Passed: $($passedSuites.Count) / 1 suites" -ForegroundColor Green

if ($failedSuites.Count -gt 0) {
    Write-Host " Failed: $($failedSuites.Count) suites" -ForegroundColor Red
    foreach ($failed in $failedSuites) {
        Write-Host "   - $failed" -ForegroundColor Red
    }
    Write-Host "`nREGRESSION GATE FAILED: One or more test suites failed." -ForegroundColor Red
    exit 1
}

Write-Host " All $($passedSuites.Count) suites passed successfully! 100% REGRESSION GATE CLEAN." -ForegroundColor Green
exit 0
