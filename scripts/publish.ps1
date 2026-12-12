$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
dotnet publish src/EnvSecrets.Desktop/EnvSecrets.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Publish output: artifacts/publish"
