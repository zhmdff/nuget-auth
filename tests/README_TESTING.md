# Verification & Testing Guide

This folder contains the "One-Click" testing system for the `Zhmdff.Auth` package.

## 🚀 How to Run

1.  **Unit Tests**: Simply run `.\run-tests.ps1` from the root directory. It will build the project and run all xUnit tests.
2.  **Integration Tests**:
    -   Start your application (or a test host) that integrates the `Zhmdff.Auth` package.
    -   Ensure it is listening on `http://localhost:5000`.
    -   Run `.\run-tests.ps1`. It will automatically detect the running host and execute the Python-based integration suite.

## 📁 Files

-   `run-tests.ps1`: The main PowerShell runner.
-   `tests/integration_test.py`: Python script to test API endpoints (Login, Register, Refresh, Logout).
-   `tests/requirements.txt`: Python dependencies (`requests`).

## 📊 Result Collection

Every run generates a log file named `test_results_YYYYMMDD_HHMMSS.log` in the root directory, containing a summary of the run and any failures. Detailed build and unit test logs are also saved to `build_log.txt` and `unit_tests_log.txt`.
