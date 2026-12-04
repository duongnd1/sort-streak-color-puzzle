[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$state = Join-Path $PSScriptRoot 'runs/active.json'
if (!(Test-Path -LiteralPath $state)) { throw 'No recording session has been started.' }
$active = Get-Content -Raw -Encoding UTF8 -LiteralPath $state | ConvertFrom-Json
$worker = Get-Process -Id $active.processId -ErrorAction SilentlyContinue
if ($worker -and $worker.StartTime.ToUniversalTime().Ticks -eq [long]$active.processStartTicks) {
    New-Item -ItemType File -Path (Join-Path $active.directory 'stop.request') -Force | Out-Null
    if (!$worker.WaitForExit(20000)) { throw "Recorder is still finalizing. Session is at $($active.directory)." }
}
$result = Join-Path $active.directory 'session.json'
if (!(Test-Path -LiteralPath $result)) { throw "Recorder ended without a report at $($active.directory)." }
$summary = Get-Content -Raw -Encoding UTF8 -LiteralPath $result | ConvertFrom-Json
if ($summary.status -notin @('complete', 'partial')) { throw "Recording did not finish. See $result." }
$python = if ($active.python) { $active.python } else { 'python' }
& $python (Join-Path $PSScriptRoot 'record.py') analyze $active.directory | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Analyzer exited with status $LASTEXITCODE." }
$summary = Get-Content -Raw -Encoding UTF8 -LiteralPath $result | ConvertFrom-Json
$summary | Add-Member -NotePropertyName directory -NotePropertyValue $active.directory -PassThru
