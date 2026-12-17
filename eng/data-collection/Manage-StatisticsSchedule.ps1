[CmdletBinding()]
param(
    [ValidateSet('Plan', 'Install', 'Status', 'Sync', 'ScheduledSync')]
    [string]$Mode = 'Plan',
    [string]$Python,
    [string]$BriefPath,
    [datetime]$Since,
    [datetime]$Date
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$taskName = 'Hongdal-StatisticsPressReleases'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$collector = Join-Path $PSScriptRoot 'statistics_releases.py'
$output = Join-Path $repo 'artifacts/local/public-data/statistics-releases'

if ($Mode -eq 'Status') {
    $task = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
    if ($null -eq $task) { throw "Scheduled task is absent: $taskName" }
    $task | Select-Object TaskName, State, Triggers, Actions, Settings
    $task | Get-ScheduledTaskInfo | Select-Object LastRunTime, LastTaskResult, NextRunTime, NumberOfMissedRuns
    return
}

if (!$Python) {
    $bundledPython = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
    if (Test-Path -LiteralPath $bundledPython -PathType Leaf) {
        $Python = $bundledPython
    } else {
        $pythonCommand = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $pythonCommand) { $Python = $pythonCommand.Source }
    }
}
if (!$Python -or !(Test-Path -LiteralPath $Python -PathType Leaf)) {
    throw 'Python executable is missing. Specify its full path with -Python.'
}
if (!(Test-Path -LiteralPath $collector -PathType Leaf)) { throw "Collector not found: $collector" }
$Python = [IO.Path]::GetFullPath($Python)
if (!$BriefPath) {
    $BriefPath = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'AI영상생성/02-작업/드라마/통계모음'
}
$BriefPath = [IO.Path]::GetFullPath($BriefPath)
$kst = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(9))
$sinceText = if ($PSBoundParameters.ContainsKey('Since')) { $Since.ToString('yyyy-MM-dd') } else { $kst.ToString('yyyy-MM-dd') }

if ($Mode -in @('Plan', 'Install')) {
    $account = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    if ([TimeZoneInfo]::Local.Id -ne 'Korea Standard Time') {
        throw 'The scheduled times require the Windows Korea Standard Time zone.'
    }
    $quoted = @($PSCommandPath, $Python, $BriefPath) | ForEach-Object { '"' + ($_ -replace '(\\+)$', '$1$1') + '"' }
    $arguments = '-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File {0} -Mode ScheduledSync -Python {1} -BriefPath {2} -Since {3}' -f ($quoted + $sinceText)
    $windowsPowerShell = Join-Path $env:WINDIR 'System32/WindowsPowerShell/v1.0/powershell.exe'
    $action = New-ScheduledTaskAction -Execute $windowsPowerShell -Argument $arguments -WorkingDirectory $repo
    $weekdays = @('Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday')
    $morning = New-ScheduledTaskTrigger -Weekly -DaysOfWeek $weekdays -At ([datetime]::Today.AddHours(8).AddMinutes(40))
    $noon = New-ScheduledTaskTrigger -Weekly -DaysOfWeek $weekdays -At ([datetime]::Today.AddHours(12).AddMinutes(40))
    $logon = New-ScheduledTaskTrigger -AtLogOn -User $account
    $logon.Delay = 'PT2M'
    $principal = New-ScheduledTaskPrincipal -UserId $account -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 40) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries

    if ($Mode -eq 'Plan') {
        [pscustomobject]@{
            TaskName = $taskName
            Schedule = 'Mon–Fri 08:40 and 12:40 KST, plus logon +2 minutes'
            CatchUp = $settings.StartWhenAvailable
            Action = $action
            BriefPath = $BriefPath
            ArtifactPath = $output
        }
        return
    }

    $existing = Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    if ($null -ne $existing -and ($existing.TaskPath -ne '\' -or
        @($existing.Actions).Count -ne 1 -or
        -not $existing.Actions[0].Arguments.Contains('-File "' + $PSCommandPath + '"'))) {
        throw "An existing task named $taskName belongs to another action or checkout."
    }
    Register-ScheduledTask -TaskName $taskName -TaskPath '\' -Action $action -Trigger @($morning, $noon, $logon) -Principal $principal -Settings $settings -Description 'Collects dated Hongdal public statistical press releases and writes local briefs.' -Force | Select-Object TaskName, TaskPath, State
    Get-ScheduledTaskInfo -TaskName $taskName -TaskPath '\' | Select-Object NextRunTime, LastTaskResult
    return
}

$collectorArgs = @('-B', '-X', 'utf8', $collector, '--briefs', $BriefPath, '--since', $sinceText)
if ($PSBoundParameters.ContainsKey('Date')) { $collectorArgs += @('--date', $Date.ToString('yyyy-MM-dd')) }
& $Python @collectorArgs
exit $LASTEXITCODE
