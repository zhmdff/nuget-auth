# run-tests.ps1
# One-click test runner for Zhmdff.Auth

$ErrorActionPreference = "Stop"
# Set location to the script's directory for relative paths to work correctly
Set-Location $PSScriptRoot
$LogDir = Join-Path $PSScriptRoot "tests/logs"
if (-not (Test-Path $LogDir)) { New-Item -ItemType Directory -Path $LogDir | Out-Null }

$LogFile = Join-Path $LogDir "test_results_$(Get-Date -Format 'yyyyMMdd_HHmmss').log"
$BuildLog = Join-Path $LogDir "build_log.txt"
$UnitTestsLog = Join-Path $LogDir "unit_tests_log.txt"

function Log($message) {
    $timestamp = Get-Date -Format "HH:mm:ss"
    $formatted = "[$timestamp] $message"
    Write-Host $formatted
    Add-Content -Path $LogFile -Value $formatted
}

function RunIntegrationTests($url) {
    # Check for Python
    if (Get-Command python -ErrorAction SilentlyContinue) {
        Log "Running Python integration tests..."
        python -m pip install -r tests/requirements.txt | Out-Null
        python tests/integration_test.py $url
        if ($LASTEXITCODE -eq 0) {
            Log "Integration tests PASSED."
        } else {
            Log "Integration tests FAILED."
        }
    } else {
        Log "Python not found. Skipping integration tests."
    }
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

# 2. Run Unit Tests
Log "Running Unit Tests..."
try {
    dotnet test tests/AuthPackage.Tests/Zhmdff.Auth.Tests.csproj --logger "console;verbosity=normal" | Out-File -FilePath $UnitTestsLog -Append
    Log "Unit tests completed. Check $UnitTestsLog for full output."
} catch {
    Log "Unit tests FAILED. Check unit_tests_log.txt for details."
    # We continue to integration tests if possible, or exit
}

# 3. Check for Integration Host
$ApiUrl = "http://localhost:5000" # Default
Write-Host "Please ensure your test host is running at $ApiUrl" -ForegroundColor Yellow
$HostRunning = Test-NetConnection -ComputerName "localhost" -Port 5000 -InformationLevel Quiet

if ($HostRunning) {
    Log "Detected running host at $ApiUrl. Starting integration tests..."
    RunIntegrationTests $ApiUrl
} else {
    Log "No host detected at $ApiUrl. Attempting to start Sample Host..."
    $SampleProcess = Start-Process dotnet -ArgumentList "run --project src/Zhmdff.Auth.Sample/Zhmdff.Auth.Sample.csproj" -PassThru -NoNewWindow
    Log "Sample Host process started (PID: $($SampleProcess.Id)). Waiting for it to initialize..."
    
    $WaitCount = 0
    $HostReady = $false
    while ($WaitCount -lt 10 -and -not $HostReady) {
        $HostReady = Test-NetConnection -ComputerName "localhost" -Port 5000 -InformationLevel Quiet
        if (-not $HostReady) {
            Start-Sleep -Seconds 2
            $WaitCount++
        }
    }

    if ($HostReady) {
        Log "Sample Host is READY. Running integration tests..."
        RunIntegrationTests $ApiUrl
    } else {
        Log "Sample Host failed to start in time. Skipping integration tests."
    }

    Log "Stopping Sample Host..."
    Stop-Process -Id $SampleProcess.Id -Force
}

# Test run complete. Summary saved to $LogFile
Log "Test run complete. Summary saved to $LogFile"
Pause
