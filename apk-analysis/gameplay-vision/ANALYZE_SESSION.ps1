[CmdletBinding()]
param(
    [string]$Session,
    [string]$Python = 'python',
    [switch]$Benchmark,
    [string]$References,
    [string]$Video,
    [string]$Sprites,
    [string]$Archive
)

$ErrorActionPreference = 'Stop'
if ($Video) {
    if (!$Session) { throw 'Supply a new output folder with -Session when importing -Video.' }
    $videoArgs = @('video', $Video, $Session)
    if ($References) { $videoArgs += @('--references', $References) }
    if ($Sprites) { $videoArgs += @('--sprites', $Sprites) }
    if ($Archive) { $videoArgs += @('--archive', $Archive) }
    & $Python (Join-Path $PSScriptRoot 'record.py') @videoArgs
} elseif ($Benchmark) {
    $benchmarkArgs = @('--output', (Join-Path $PSScriptRoot 'runs/benchmark.json'))
    if ($References) { $benchmarkArgs += @('--references', $References) }
    if ($Archive) { $benchmarkArgs += @('--archive', $Archive) }
    & $Python (Join-Path $PSScriptRoot 'benchmark.py') @benchmarkArgs
} else {
    if (!$Session) {
        $state = Join-Path $PSScriptRoot 'runs/active.json'
        if (!(Test-Path -LiteralPath $state)) { throw 'Supply a session path or start a session first.' }
        $Session = (Get-Content -Raw -Encoding UTF8 -LiteralPath $state | ConvertFrom-Json).directory
    }
    & $Python (Join-Path $PSScriptRoot 'record.py') analyze $Session
}
if ($LASTEXITCODE -ne 0) { throw "Analyzer exited with status $LASTEXITCODE." }
