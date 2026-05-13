# .\run-tests.ps1                        Default: Errors + Final Status only
# .\run-tests.ps1 -OutputMode Full       Show everything
# .\run-tests.ps1 -OutputMode Warnings

param(
    [switch]$Pause,
    [ValidateSet('Minimal', 'Errors', 'Warnings', 'Full')]
    [string]$OutputMode = 'Minimal'
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$LogDir = Join-Path $PSScriptRoot "tests/logs"
if (-not (Test-Path $LogDir)) { New-Item -ItemType Directory -Path $LogDir | Out-Null }

$LogFile  = Join-Path $LogDir "test_results_$(Get-Date -Format 'yyyyMMdd_HHmmss').log"
$BuildLog = Join-Path $LogDir "build_log.txt"
$TestsLog = Join-Path $LogDir "tests_log.txt"

function Log($message) {
    $timestamp = Get-Date -Format "HH:mm:ss"
    $formatted = "[$timestamp] $message"
    Write-Host $formatted
    Add-Content -Path $LogFile -Value $formatted
}
Log "Starting Zhmdff.Auth Test Suite (Mode: $OutputMode)..."

# 1. Build Solution
Log "Building solution..."
try {
    dotnet build | Out-File -FilePath $BuildLog
    Log "Build successful."
} catch {
    Log "Build FAILED. Check build_log.txt for details."
    exit 1
}

# 2. Run Tests
Log "Running Tests..."
try {
    # Capture all output as string array for safe filtering
    $rawOutput = (dotnet test tests/AuthPackage.Tests/Zhmdff.Auth.Tests.csproj --logger "console;verbosity=normal" 2>&1) | Out-String -Stream

    # Always save complete output for debugging
    $rawOutput | Out-File -FilePath $TestsLog -Append

    # Filter console display
    $filteredOutput = switch ($OutputMode) {
        'Minimal' {
            $rawOutput | Where-Object {
                $_ -match '(?i)\b(error|failed|fail|exception|assert|error message|stack trace|test run|total tests|total time|duration)\b' -or
                $_ -match '(?i)^\s*(Test Run|Total tests|Passed|Failed|Skipped|Total time|Duration)'
            }
        }
        'Errors'   { $rawOutput | Where-Object { $_ -match '(?i)\b(error|failed|fail|exception|assert|error message|stack trace)\b' } }
        'Warnings' { $rawOutput | Where-Object { $_ -match '(?i)\b(warning|warn)\b' } }
        'Full'     { $rawOutput }
    }

    # Show results
    if ($filteredOutput -and $filteredOutput -notmatch '^\s*$') {
        $filteredOutput | Write-Host
    } else {
        Write-Host "No $($OutputMode.ToLower()) messages found."
    }

    Log "Tests completed. Full output saved to $TestsLog"
} catch {
    Log "Tests FAILED. Check tests_log.txt for details."
}

Log "Test run complete."
if ($Pause) { Pause }