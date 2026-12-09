[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('skip-build')]
    [string]$Mode,

    [Alias('skip-build')]
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appName = 'Windows11ContextMenuManager'
$solutionPath = Join-Path $repoRoot "$appName.sln"
$appDirectory = Join-Path $repoRoot "artifacts\bin\$appName\debug"
$appPath = Join-Path $appDirectory "$appName.exe"
$shouldBuild = -not ($SkipBuild -or $Mode -eq 'skip-build')

if (-not $shouldBuild -and -not (Test-Path -LiteralPath $appPath -PathType Leaf)) {
    throw "App executable not found at '$appPath'. Run the script without skip-build first."
}

$runningApps = @(Get-Process -Name $appName -ErrorAction SilentlyContinue)
if ($runningApps.Count -gt 0) {
    $runningApps | Stop-Process -PassThru | Wait-Process -Timeout 10
}

if ($shouldBuild) {
    & dotnet build $solutionPath --configuration Debug
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE."
    }
}

Start-Process -FilePath $appPath -WorkingDirectory $appDirectory -WindowStyle Normal
