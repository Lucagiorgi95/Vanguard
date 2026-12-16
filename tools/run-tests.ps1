<#
.SYNOPSIS
    Runs the EditMode tests in batch mode and prints a summary.
.DESCRIPTION
    Close the project in the Unity Editor first: Unity cannot open the same project twice.
    Exit code 0 = all tests passed, 1 = failures or compile errors.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\run-tests.ps1
#>
param(
    [string]$UnityVersion = "6000.7.0f1",
    [string]$UnityPath = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe",
    [string]$Platform = "EditMode"
)

$ErrorActionPreference = "Stop"
$projectPath = Split-Path -Parent $PSScriptRoot
$resultsDir = Join-Path $projectPath "TestResults"
New-Item -ItemType Directory -Force $resultsDir | Out-Null
$resultsFile = Join-Path $resultsDir "$Platform-results.xml"
$logFile = Join-Path $resultsDir "$Platform-log.txt"

if (-not (Test-Path $UnityPath)) {
    Write-Error "Unity not found at '$UnityPath'. Pass -UnityPath or install $UnityVersion from Unity Hub."
}

Write-Host "Running $Platform tests with Unity $UnityVersion..."
$process = Start-Process -FilePath $UnityPath -Wait -PassThru -NoNewWindow -ArgumentList @(
    "-batchmode", "-projectPath", "`"$projectPath`"",
    "-runTests", "-testPlatform", $Platform,
    "-testResults", "`"$resultsFile`"",
    "-logFile", "`"$logFile`""
)

if (-not (Test-Path $resultsFile)) {
    Write-Host "No test results: probably compile errors. See $logFile" -ForegroundColor Red
    Select-String -Path $logFile -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { $_.Line }
    exit 1
}

[xml]$results = Get-Content $resultsFile
$run = $results.'test-run'
Write-Host ("Result: {0}  total={1} passed={2} failed={3} skipped={4}" -f $run.result, $run.total, $run.passed, $run.failed, $run.skipped)
$results.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
    Write-Host ("FAILED {0}: {1}" -f $_.fullname, $_.failure.message.'#cdata-section') -ForegroundColor Red
}

if ($process.ExitCode -ne 0) { exit 1 }
exit 0
