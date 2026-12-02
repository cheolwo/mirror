[CmdletBinding()]
param(
    [ValidateSet('Plan', 'Install', 'Status', 'Sync', 'ScheduledSync')]
    [string]$Mode = 'Plan',
    [string]$Python,
    [string]$Source,
    [string]$State,
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$taskName = 'Hongdal-OpenDART-CompanyDisclosures'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$collector = Join-Path $PSScriptRoot 'company_disclosures.py'

if ($Mode -eq 'Status') {
    $task = Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    if ($null -eq $task) {
        throw "Scheduled task is absent: $taskName"
    }
    $task | Select-Object TaskName, TaskPath, State, Principal, Triggers, Actions, Settings
    $task | Get-ScheduledTaskInfo | Select-Object LastRunTime, LastTaskResult, NextRunTime, NumberOfMissedRuns
    return
}

if (-not $Source) {
    $documents = [Environment]::GetFolderPath('MyDocuments')
    $Source = Join-Path $documents 'Codex/2026-11-27/opendart-volume100'
}
if (-not $State) { $State = Join-Path $Source 'daily' }
if (-not $OutputPath) { $OutputPath = Join-Path $repo 'artifacts/local/public-data/companies' }
$Source = [IO.Path]::GetFullPath($Source)
$State = [IO.Path]::GetFullPath($State)
$OutputPath = [IO.Path]::GetFullPath($OutputPath)

if (-not $Python) {
    $bundledPython = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
    if (Test-Path -LiteralPath $bundledPython -PathType Leaf) {
        $Python = $bundledPython
    } else {
        $pythonCommand = Get-Command 'python.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $pythonCommand) { $Python = $pythonCommand.Source }
    }
}
if (-not $Python -or -not (Test-Path -LiteralPath $Python -PathType Leaf)) {
    throw 'Python executable is missing. Specify its full path with -Python.'
}
$Python = [IO.Path]::GetFullPath($Python)
if (-not (Test-Path -LiteralPath (Join-Path $Source 'targets.tsv') -PathType Leaf)) {
    throw "Target list is missing from the source directory: $Source"
}
if (-not (Test-Path -LiteralPath $collector -PathType Leaf)) {
    throw "Collector is missing: $collector"
}

if ($Mode -in @('Plan', 'Install')) {
    $account = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $localZone = [TimeZoneInfo]::Local.Id
    if ($localZone -ne 'Korea Standard Time') {
        throw "The schedule requires Windows Korea Standard Time for 07:10 KST. Current zone: $localZone"
    }
    $quotedPaths = @($PSCommandPath, $Python, $Source, $State, $OutputPath) | ForEach-Object {
        '"' + ($_ -replace '(\\+)$', '$1$1') + '"'
    }
    $commandArguments = '-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File {0} -Mode ScheduledSync -Python {1} -Source {2} -State {3} -OutputPath {4}' -f $quotedPaths
    $windowsPowerShell = Join-Path $env:WINDIR 'System32/WindowsPowerShell/v1.0/powershell.exe'
    $action = New-ScheduledTaskAction -Execute $windowsPowerShell -Argument $commandArguments -WorkingDirectory $repo
    $clock = New-ScheduledTaskTrigger -Daily -At ([datetime]::Today.AddHours(7).AddMinutes(10))
    $logon = New-ScheduledTaskTrigger -AtLogOn -User $account
    $logon.Delay = 'PT2M'
    $principal = New-ScheduledTaskPrincipal -UserId $account -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew `
        -ExecutionTimeLimit (New-TimeSpan -Hours 3) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 30) `
        -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries

    if ($Mode -eq 'Plan') {
        [pscustomobject]@{
            TaskName = $taskName
            Account = $account
            Schedule = '07:10 KST and 2 minutes after account logon'
            Action = $action
            CatchUp = $settings.StartWhenAvailable
            PrivateRunLog = Join-Path $State 'windows-schedule.log'
        }
        return
    }

    $existing = Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
    if ($null -ne $existing -and ($existing.TaskPath -ne '\' -or
        @($existing.Actions).Count -ne 1 -or
        -not $existing.Actions[0].Arguments.Contains('-File "' + $PSCommandPath + '"'))) {
        throw "An existing task named $taskName belongs to another action or checkout."
    }
    Register-ScheduledTask -TaskName $taskName -TaskPath '\' -Action $action -Trigger @($clock, $logon) `
        -Principal $principal -Settings $settings -Description 'Refreshes the private Hongdal company disclosure data.' `
        -Force | Select-Object TaskName, TaskPath, State
    Get-ScheduledTaskInfo -TaskName $taskName -TaskPath '\' | Select-Object NextRunTime, LastTaskResult
    return
}

if ($Mode -eq 'ScheduledSync') {
    $pensionCollector = Join-Path $repo 'artifacts/local/public-data/company-public-20261130/codex-reconcile-r1/collect_nps_history.py'
    if (Test-Path -LiteralPath $pensionCollector -PathType Leaf) {
        try {
            & $Python -B -X utf8 $pensionCollector --scheduled
            if ($LASTEXITCODE -ne 0) {
                Write-Warning "국민연금 월별 확인이 중단됐습니다. 회사 공시 갱신을 이어갑니다."
            }
        } catch {
            Write-Warning "국민연금 월별 확인 실행 오류입니다. 회사 공시 갱신을 이어갑니다."
        }
    }
}

$kstNow = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(9))
$dueDate = $kstNow.AddHours(-7).AddMinutes(-10).ToString('yyyy-MM-dd')
$successMarker = Join-Path $State 'windows-schedule-last-success.txt'
if ($Mode -eq 'ScheduledSync' -and (Test-Path -LiteralPath $successMarker -PathType Leaf) -and
    ([IO.File]::ReadAllText($successMarker).Trim() -eq $dueDate)) {
    exit 0
}

$null = [IO.Directory]::CreateDirectory($State)
$runLog = Join-Path $State 'windows-schedule.log'
function Write-RunStatus([string]$Status) {
    $stamp = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(9)).ToString('o')
    Add-Content -LiteralPath $runLog -Value "$stamp $Mode $Status" -Encoding UTF8
}

$previousKey = $env:DART_API_KEY
if ([string]::IsNullOrWhiteSpace($env:DART_API_KEY)) {
    $env:DART_API_KEY = [Environment]::GetEnvironmentVariable('DART_API_KEY', 'User')
}
if ([string]::IsNullOrWhiteSpace($env:DART_API_KEY)) {
    Write-RunStatus 'key-missing'
    Write-Warning 'DART_API_KEY is missing from the process and current Windows user environment.'
    exit 2
}

Write-RunStatus 'started'
try {
    & $Python -B -X utf8 $collector sync --source $Source --state $State --output $OutputPath
    $code = $LASTEXITCODE
    Write-RunStatus "exited=$code"
    if ($code -eq 0 -and $Mode -eq 'ScheduledSync') {
        [IO.File]::WriteAllText($successMarker, $dueDate)
    }
} finally {
    $env:DART_API_KEY = $previousKey
}
exit $code
