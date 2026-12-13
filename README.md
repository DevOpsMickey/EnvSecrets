# EnvSecrets

EnvSecrets is a local Windows desktop vault for project configuration and secrets. It keeps environment variables, JSON config, and `.env` files on this computer. Secret values are encrypted with AES-256-GCM. The master password is never stored.

Each project has environments such as Development and Production. Configuration is shown as a JSON tree. You can import and export `.env` files, and every secret change keeps a previous version.

The database file itself is not fully encrypted. Project names, paths, and audit text can be read if someone copies `vault.db`. Secret values stay encrypted.

## Download

The portable Windows executable, with no installer, is on [Releases](https://github.com/DevOpsMickey/EnvSecrets/releases).

## Run from source

You need Windows and the [.NET SDK 10](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/EnvSecrets.Desktop/EnvSecrets.Desktop.csproj
```

The first launch creates a vault with a master password of at least 12 characters. The recovery key is shown once. Store it outside this computer. Data is saved in `%LocalAppData%\EnvSecrets\vault.db`.

Build and run the tests:

```powershell
./scripts/verify.ps1
```

Build a portable Windows executable:

```powershell
./scripts/publish.ps1
```

The executable is written to `artifacts/publish/EnvSecrets.Desktop.exe`.

## What it includes

- Projects, favorites, recent projects, and environments
- Configuration tree, secret history, and an audit log that does not show secret values
- JSON and `.env` import and export
- Light, dark, and system theme, in Spanish (es-MX) and English (en-US)

MIT license. See [LICENSE](LICENSE).
