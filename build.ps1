[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [switch]$Test,

    [switch]$Run
)

$ErrorActionPreference = 'Stop'

$repoRoot = $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\KingoftheSandbox\KingoftheSandbox.csproj'
$solutionPath = Join-Path $repoRoot 'KingoftheSandbox.sln'
$exePath = Join-Path $repoRoot "src\KingoftheSandbox\bin\$Configuration\net8.0-windows\KingoftheSandbox.exe"

Write-Host "Building KingoftheSandbox ($Configuration)..." -ForegroundColor Cyan

# Disable C# Dev Kit's .NET 10 ProjectData hook so builds work cleanly on .NET 8 SDK from VS Code terminals
$msbuildArgs = @(
    '-p:EnableProjectDataOnBuild=false'
)

if ($Test) {
    dotnet build $solutionPath -c $Configuration @msbuildArgs --verbosity minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "Running unit tests..." -ForegroundColor Cyan
    dotnet test $solutionPath -c $Configuration --no-build --verbosity minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
else {
    dotnet build $projectPath -c $Configuration @msbuildArgs --verbosity minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if (-not (Test-Path $exePath)) {
    throw "Build completed, but expected binary was not found at: $exePath"
}

Write-Host ""
Write-Host "Build succeeded!" -ForegroundColor Green
Write-Host "Binary: $exePath" -ForegroundColor Yellow

if ($Run) {
    Write-Host "Launching KingoftheSandbox..." -ForegroundColor Cyan
    Start-Process -FilePath $exePath
}
