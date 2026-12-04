[CmdletBinding()]
param(
    [string]$Serial,
    [string]$Adb,
    [string]$Python = 'python',
    [string]$References,
    [string]$Sprites,
    [string]$Archive,
    [string]$Config,
    [string]$Output,
    [double]$Seconds,
    [switch]$NoPreview
)

$ErrorActionPreference = 'Stop'
$runner = Join-Path $PSScriptRoot 'record.py'
$runs = Join-Path $PSScriptRoot 'runs'
$state = Join-Path $runs 'active.json'
$toolsDirectory = Join-Path $PSScriptRoot '.tools'
$server = Join-Path $toolsDirectory 'scrcpy-server-v4.0'
$serverHash = '84924BD564A1EB6089C872C7521F968058977F91F5FF02514A8C74AFF3210F3A'
New-Item -ItemType Directory -Path $runs,$toolsDirectory -Force | Out-Null
if (Test-Path -LiteralPath $state) {
    $active = Get-Content -Raw -Encoding UTF8 -LiteralPath $state | ConvertFrom-Json
    $previous = Get-Process -Id $active.processId -ErrorAction SilentlyContinue
    if ($previous -and $previous.StartTime.ToUniversalTime().Ticks -eq [long]$active.processStartTicks) {
        throw "A recording is already running at $($active.directory)."
    }
}
if (!(Test-Path -LiteralPath $server) -or (Get-FileHash -LiteralPath $server -Algorithm SHA256).Hash -ne $serverHash) {
    $download = "$server.download"
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/Genymobile/scrcpy/releases/download/v4.0/scrcpy-server-v4.0' -OutFile $download
    if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $serverHash) {
        throw 'Download did not match the pinned scrcpy server SHA-256.'
    }
    Move-Item -LiteralPath $download -Destination $server -Force
}
if (!$Output) {
    $Output = Join-Path $runs ((Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 6))
}
$directory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (Test-Path -LiteralPath $directory) { throw "Recording directory already exists at $directory." }
New-Item -ItemType Directory -Path $directory | Out-Null
$launch = @('"-u"', ('"' + $runner + '"'), 'live', '--output', ('"' + $directory + '"'))
foreach ($option in @(
    @{ Flag = '--serial'; Value = $Serial }, @{ Flag = '--adb'; Value = $Adb },
    @{ Flag = '--references'; Value = $References }, @{ Flag = '--sprites'; Value = $Sprites },
    @{ Flag = '--archive'; Value = $Archive },
    @{ Flag = '--config'; Value = $Config }
)) {
    if ($option.Value) {
        if ($option.Value.Contains('"')) { throw "Invalid quote in $($option.Flag)." }
        $launch += @($option.Flag, ('"' + $option.Value + '"'))
    }
}
if ($Seconds -gt 0) {
    $launch += @('--seconds', $Seconds.ToString([Globalization.CultureInfo]::InvariantCulture))
}
if ($NoPreview) { $launch += '--no-preview' }
$worker = Start-Process -FilePath $Python -ArgumentList $launch -WindowStyle Hidden -WorkingDirectory (Get-Location).Path -PassThru `
    -RedirectStandardOutput (Join-Path $directory 'worker.stdout.txt') `
    -RedirectStandardError (Join-Path $directory 'worker.stderr.txt')
$identity = @{ directory = $directory; processId = $worker.Id; processStartTicks = [string]$worker.StartTime.ToUniversalTime().Ticks; python = $Python }
$identity | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath $state
$timeout = (Get-Date).AddSeconds(27)
$ready = Join-Path $directory 'ready.json'
while (!(Test-Path -LiteralPath $ready) -and !$worker.HasExited -and (Get-Date) -lt $timeout) {
    Start-Sleep -Milliseconds 250
    $worker.Refresh()
}
if (!(Test-Path -LiteralPath $ready)) {
    $session = Join-Path $directory 'session.json'
    if (Test-Path -LiteralPath $session) {
        $summary = Get-Content -Raw -Encoding UTF8 -LiteralPath $session | ConvertFrom-Json
        if ($summary.error) { throw $summary.error }
    }
    if (!$worker.HasExited) { New-Item -ItemType File -Path (Join-Path $directory 'stop.request') -Force | Out-Null }
    throw "Recorder did not receive a live frame. See $directory."
}
$directory
