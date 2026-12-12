$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
dotnet test EnvSecrets.slnx -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
