[CmdletBinding()]
param(
    [string]$Compiler = (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    [string]$ProfileResults
)

$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path $PSScriptRoot -Parent) 'Sort Streak Color Puzzle'
$scripts = Join-Path $project 'Assets\Scripts'
$levelData = Join-Path $project 'Assets\Resources\Levels\LevelBank.txt'
$work = Join-Path $env:TEMP ('sort-regression-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

$board = Join-Path $scripts 'Board.cs'
$verifiedBoard = Join-Path $scripts 'VerifiedBoard.cs'
$verifiedDifficulty = Join-Path $scripts 'VerifiedDifficulty.cs'
$levelBank = Join-Path $scripts 'LevelBank.cs'
$playFlow = Join-Path $scripts 'PlayFlow.cs'
$ropeOrder = Join-Path $scripts 'RopeOrder.cs'
if (!$ProfileResults) { $ProfileResults = Join-Path $work 'profile-results.csv' }
$jobs = @(
    @{ Name = 'segments'; File = 'verify-ordinary-segments.cs'; Extra = @(); Arguments = @() },
    @{ Name = 'verified-execution'; File = 'verify-segment-execution.cs'
        Extra = @($levelBank, $playFlow); Arguments = @($levelData, $ProfileResults) },
    @{ Name = 'mechanics'; File = 'task-02-mechanics-v1\verify-mechanics.cs'
        Extra = @($ropeOrder, $levelBank, $playFlow)
        Arguments = @($levelData, (Join-Path $work 'transitions.json')) },
    @{ Name = 'legacy-solver'; File = 'task-03-solver-v1\measure-unity-solver.cs'
        Extra = @($levelBank, $playFlow)
        Arguments = @($levelData, (Join-Path $work 'measurements.json')) }
)

foreach ($job in $jobs) {
    $source = Join-Path $PSScriptRoot $job.File
    $binary = Join-Path $work ($job.Name + '.exe')
    $extra = $job.Extra
    $arguments = $job.Arguments
    & $Compiler /nologo /r:System.Web.Extensions.dll "/out:$binary" $source $board $verifiedBoard $verifiedDifficulty @extra
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed for $($job.Name)." }
    & $binary @arguments
    if ($LASTEXITCODE -ne 0) { throw "Regression failed for $($job.Name)." }
}

"LevelBank SHA-256 $((Get-FileHash -LiteralPath $levelData).Hash)"
"Temporary results $work"
