# run-tests.ps1
# One-click test runner for Zhmdff.Auth

$ErrorActionPreference = "Stop"
# Set location to the script's directory for relative paths to work correctly
Set-Location $PSScriptRoot
$LogDir = Join-Path $PSScriptRoot "tests/logs"
if (-not (Test-Path $LogDir)) { New-Item -ItemType Directory -Path $LogDir | Out-Null }

$LogFile = Join-Path $LogDir "test_results_$(Get-Date -Format 'yyyyMMdd_HHmmss').log"
$BuildLog = Join-Path $LogDir "build_log.txt"
$TestsLog = Join-Path $LogDir "tests_log.txt"

function Log($message) {
    $timestamp = Get-Date -Format "HH:mm:ss"
    $formatted = "[$timestamp] $message"
    Write-Host $formatted
    Add-Content -Path $LogFile -Value $formatted
}

Log "Starting Zhmdff.Auth Test Suite..."

# 1. Build Solution
Log "Building solution..."
try {
    dotnet build | Out-File -FilePath $BuildLog
    Log "Build successful."
} catch {
    Log "Build FAILED. Check build_log.txt for details."
    exit 1
}

# 2. Run Tests (Unit and Integration)
Log "Running Tests..."
try {
    dotnet test tests/AuthPackage.Tests/Zhmdff.Auth.Tests.csproj --logger "console;verbosity=normal" | Out-File -FilePath $TestsLog -Append
    Log "Tests completed. Check $TestsLog for full output."
} catch {
    Log "Tests FAILED. Check tests_log.txt for details."
}

# Test run complete. Summary saved to $LogFile
Log "Test run complete. Summary saved to $LogFile"
Pause
