param(
    [string]$WorkerFolder
)

$ErrorActionPreference = "Stop"
$workerTaskName = "PayPing Background Worker"
$watcherTaskName = "PayPing Worker Deploy Watcher"

$workerTask = Get-ScheduledTask -TaskName $workerTaskName
if (-not $WorkerFolder) {
    $WorkerFolder = $workerTask.Actions[0].WorkingDirectory
}

if ([string]::IsNullOrWhiteSpace($WorkerFolder)) {
    $startScript = "C:\PayPingSecrets\Start-PayPingWorker.ps1"
    if (Test-Path $startScript) {
        $startScriptText = Get-Content -Path $startScript -Raw
        if ($startScriptText -match '([A-Za-z]:\\[^''"]+UpiMonitor\.Worker\.dll)') {
            $WorkerFolder = Split-Path -Parent $Matches[1]
        }
        elseif ($startScriptText -match 'Set-Location\s+[''"]?([A-Za-z]:\\[^''"\r\n]+)') {
            $WorkerFolder = $Matches[1]
        }
    }
}

if ([string]::IsNullOrWhiteSpace($WorkerFolder)) {
    $dll = Get-ChildItem -Path "C:\" -Filter "UpiMonitor.Worker.dll" -Recurse -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($dll) {
        $WorkerFolder = $dll.DirectoryName
    }
}

if ([string]::IsNullOrWhiteSpace($WorkerFolder)) {
    throw "Worker folder was not provided and could not be detected. Re-run with -WorkerFolder."
}

if (-not (Test-Path $WorkerFolder)) {
    throw "Worker folder not found: $WorkerFolder"
}

$sourceWatcher = Join-Path $PSScriptRoot "Watch-PayPingWorkerDeploy.ps1"
$targetWatcher = Join-Path $WorkerFolder "Watch-PayPingWorkerDeploy.ps1"
Copy-Item -Path $sourceWatcher -Destination $targetWatcher -Force

$action = New-ScheduledTaskAction `
    -Execute "powershell.exe" `
    -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$targetWatcher`"" `
    -WorkingDirectory $WorkerFolder

$startupTrigger = New-ScheduledTaskTrigger -AtStartup
$repeatTrigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 1) -RepetitionDuration (New-TimeSpan -Days 9999)
$principal = New-ScheduledTaskPrincipal -UserId "SYSTEM" -LogonType ServiceAccount -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -ExecutionTimeLimit ([TimeSpan]::Zero)

Register-ScheduledTask `
    -TaskName $watcherTaskName `
    -Action $action `
    -Trigger @($startupTrigger, $repeatTrigger) `
    -Principal $principal `
    -Settings $settings `
    -Force | Out-Null

Start-ScheduledTask -TaskName $watcherTaskName
Write-Host "Installed and started '$watcherTaskName' for worker folder '$WorkerFolder'."
