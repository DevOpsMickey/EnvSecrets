$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
dotnet build EnvSecrets.slnx -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
