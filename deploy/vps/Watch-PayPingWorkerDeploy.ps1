$ErrorActionPreference = "Stop"

$taskName = "PayPing Background Worker"
$workerFolder = Split-Path -Parent $MyInvocation.MyCommand.Path
$stopFlag = Join-Path $workerFolder "deploy-stop-worker.flag"
$stoppedFlag = Join-Path $workerFolder "deploy-worker-stopped.flag"
$startFlag = Join-Path $workerFolder "deploy-start-worker.flag"
$logFolder = Join-Path $workerFolder "logs"
$logFile = Join-Path $logFolder "deploy-watcher.log"

if (-not (Test-Path $logFolder)) {
    New-Item -ItemType Directory -Path $logFolder | Out-Null
}

function Write-DeployLog {
    param([string]$Message)
    $line = "{0:u} {1}" -f (Get-Date).ToUniversalTime(), $Message
    Add-Content -Path $logFile -Value $line
}

function Get-WorkerTaskState {
    return (Get-ScheduledTask -TaskName $taskName).State
}

function Stop-WorkerTask {
    $state = Get-WorkerTaskState
    if ($state -eq "Running") {
        Write-DeployLog "Stopping scheduled task '$taskName'."
        Stop-ScheduledTask -TaskName $taskName
    }

    $deadline = (Get-Date).AddSeconds(45)
    while ((Get-WorkerTaskState) -eq "Running" -and (Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 1
    }

    if ((Get-WorkerTaskState) -eq "Running") {
        throw "Scheduled task '$taskName' is still running after stop."
    }

    Set-Content -Path $stoppedFlag -Value ((Get-Date).ToUniversalTime().ToString("o"))
    Write-DeployLog "Worker stopped and ready for upload."
}

function Start-WorkerTask {
    if (Test-Path $stoppedFlag) {
        Remove-Item -Path $stoppedFlag -Force
    }
    if (Test-Path $stopFlag) {
        Remove-Item -Path $stopFlag -Force
    }
    if (Test-Path $startFlag) {
        Remove-Item -Path $startFlag -Force
    }

    if ((Get-WorkerTaskState) -ne "Running") {
        Write-DeployLog "Starting scheduled task '$taskName'."
        Start-ScheduledTask -TaskName $taskName
    }
}

Write-DeployLog "PayPing Worker deploy watcher started in '$workerFolder'."

while ($true) {
    try {
        if (Test-Path $startFlag) {
            Start-WorkerTask
        }
        elseif (Test-Path $stopFlag) {
            if (-not (Test-Path $stoppedFlag)) {
                Stop-WorkerTask
            }
        }
    }
    catch {
        Write-DeployLog "Watcher error: $($_.Exception.Message)"
    }

    Start-Sleep -Seconds 3
}
