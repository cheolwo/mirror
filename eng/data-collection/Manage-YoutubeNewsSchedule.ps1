[CmdletBinding()]
param(
    [ValidateSet('Plan', 'Install', 'Status', 'Sync', 'Remove')]
    [string]$Mode = 'Plan',
    [ValidateSet(30, 60)]
    [int]$IntervalMinutes = 60,
    [string]$Python
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$taskName = 'Hongdal-YoutubeNewsTitles'
$taskPath = '\'
$documents = [Environment]::GetFolderPath('MyDocuments')
$collector = [IO.Path]::GetFullPath((Join-Path $documents 'AI영상생성/02-작업/드라마/유튜브뉴스/유튜브뉴스_수집.py'))
$collectorDirectory = Split-Path -Parent $collector
$pollArguments = '-B -X utf8 "' + $collector + '" poll --source windows-task'
$existing = Get-ScheduledTask -TaskName $taskName -TaskPath $taskPath -ErrorAction SilentlyContinue

if ($Mode -eq 'Status') {
    if ($null -eq $existing) { throw "Scheduled task is absent: $taskName" }
    $info = $existing | Get-ScheduledTaskInfo
    $interval = @($existing.Triggers | ForEach-Object { if ($_.Repetition) { $_.Repetition.Interval } })
    [pscustomobject]@{
        TaskName = $existing.TaskName
        State = $existing.State
        ScheduleStarts = @($existing.Triggers | ForEach-Object StartBoundary)
        RepeatInterval = $interval
        LogonDelay = @($existing.Triggers |
            Where-Object { $_.CimClass.CimClassName -eq 'MSFT_TaskLogonTrigger' } | ForEach-Object Delay)
        LastRunTime = $info.LastRunTime
        LastTaskResult = $info.LastTaskResult
        NextRunTime = $info.NextRunTime
        MissedRuns = $info.NumberOfMissedRuns
        StartWhenAvailable = $existing.Settings.StartWhenAvailable
        MultipleInstances = $existing.Settings.MultipleInstances
        Executable = $existing.Actions[0].Execute
    }
    return
}

if ($Mode -in @('Install', 'Remove') -and $null -ne $existing) {
    if (@($existing.Actions).Count -ne 1 -or $existing.Actions[0].Arguments -cne $pollArguments) {
        throw "The existing $taskName action belongs to another workflow."
    }
}

if ($Mode -eq 'Remove') {
    if ($null -ne $existing) { Unregister-ScheduledTask -TaskName $taskName -TaskPath $taskPath -Confirm:$false }
    return
}

if (!(Test-Path -LiteralPath $collector -PathType Leaf)) { throw "Collector not found: $collector" }
if (!$Python) {
    $bundled = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
    $Python = if (Test-Path -LiteralPath $bundled -PathType Leaf) {
        $bundled
    } else {
        (Get-Command python.exe -CommandType Application | Select-Object -First 1).Source
    }
}
$Python = (Resolve-Path -LiteralPath $Python).ProviderPath
if ($Mode -eq 'Sync') {
    & $Python -B -X utf8 $collector poll --source manual
    exit $LASTEXITCODE
}

if ([TimeZoneInfo]::Local.Id -ne 'Korea Standard Time') {
    throw 'The schedule uses the Windows Korea Standard Time zone.'
}
$pythonw = Join-Path (Split-Path -Parent $Python) 'pythonw.exe'
if (!(Test-Path -LiteralPath $pythonw -PathType Leaf)) {
    throw "A windowless Python executable is required: $pythonw"
}
$now = Get-Date
$first = $now.Date.AddHours($now.Hour).AddMinutes(7)
while ($first -le $now) { $first = $first.AddMinutes($IntervalMinutes) }
$repeat = New-ScheduledTaskTrigger -Once -At $first -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes)
$repeat.Repetition.StopAtDurationEnd = $false
$account = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$logon = New-ScheduledTaskTrigger -AtLogOn -User $account
$logon.Delay = 'PT2M'
$principal = New-ScheduledTaskPrincipal -UserId $account -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$action = New-ScheduledTaskAction -Execute $pythonw -Argument $pollArguments -WorkingDirectory $collectorDirectory

if ($Mode -eq 'Plan') {
    [pscustomobject]@{
        TaskName = $taskName
        StartsAtKst = $first
        RepeatInterval = $repeat.Repetition.Interval
        RepeatDuration = $repeat.Repetition.Duration
        LogonDelay = $logon.Delay
        StartWhenAvailable = $settings.StartWhenAvailable
        Action = $action
    }
    return
}

Register-ScheduledTask -TaskName $taskName -TaskPath $taskPath -Action $action -Trigger @($repeat, $logon) -Principal $principal -Settings $settings -Description 'Collects public YouTube news titles and short descriptions from channel feeds.' -Force |
    Select-Object TaskName, TaskPath, State
Get-ScheduledTaskInfo -TaskName $taskName -TaskPath $taskPath | Select-Object NextRunTime, LastTaskResult