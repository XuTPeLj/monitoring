$ErrorActionPreference = "Stop"

$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$dotnet = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
$project = Join-Path $repo "src\TopReport\TopReport.csproj"
$source = Join-Path $repo "src\TopReport\bin\Debug\net8.0"
$destination = "C:\Users\polzovatel\Desktop\1\top_bash"

& $dotnet build $project
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

New-Item -ItemType Directory -Force -Path $destination | Out-Null

$files = @(
    "TopReport.exe",
    "TopReport.dll",
    "TopReport.deps.json",
    "TopReport.runtimeconfig.json",
    "command.ps1",
    "columns.json"
)

foreach ($name in $files) {
    $path = Join-Path $source $name
    if (-not (Test-Path -LiteralPath $path)) { continue }
    Copy-Item -LiteralPath $path -Destination (Join-Path $destination $name) -Force
}

$savedColumns = Join-Path $env:LOCALAPPDATA "TopReport\columns.json"
$destinationColumns = Join-Path $destination "columns.json"
if (-not (Test-Path -LiteralPath $destinationColumns) -and (Test-Path -LiteralPath $savedColumns)) {
    Copy-Item -LiteralPath $savedColumns -Destination $destinationColumns -Force
}

@'
@echo off
set DOTNET_ROOT=%USERPROFILE%\.dotnet
set TOPREPORT_HISTORY=%~dp0history
start "" "%~dp0TopReport.exe"
'@ | Set-Content -LiteralPath (Join-Path $destination "Запуск.cmd") -Encoding ascii

Write-Output "Скопировано в $destination"
Get-ChildItem -LiteralPath $destination | ForEach-Object { $_.Name }
