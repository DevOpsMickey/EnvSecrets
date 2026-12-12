# EnvSecrets

Aplicación de escritorio para guardar la configuración de tus proyectos y sus secretos en este equipo. Los valores se cifran con AES-256-GCM. La contraseña maestra no se guarda.

Cada proyecto tiene entornos (Development, Production y los que definas). La configuración se ve como un árbol JSON, también se puede importar y exportar `.env`, y cada cambio de un secreto deja una versión anterior.

## Probarlo

Necesitas Windows y el [.NET SDK 10](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/EnvSecrets.Desktop/EnvSecrets.Desktop.csproj
```

La primera vez creas la bóveda con una contraseña de al menos 12 caracteres. La clave de recuperación se muestra una sola vez: guárdala fuera de la computadora. Los datos quedan en `%LocalAppData%\EnvSecrets\vault.db`.

Para compilar y ejecutar las pruebas:

```powershell
./scripts/verify.ps1
```

Para generar un ejecutable de Windows, sin instalarlo:

```powershell
./scripts/publish.ps1
```

El resultado queda en `artifacts/publish/EnvSecrets.Desktop.exe`.

## Descargar

El ejecutable portable para Windows, sin instalación, está en [Releases](https://github.com/DevOpsMickey/EnvSecrets/releases).

## Qué incluye

- Proyectos, favoritos, recientes y entornos
- Árbol de configuración, historial y auditoría sin valores secretos
- Importación y exportación JSON y `.env`
- Tema claro, oscuro o del sistema, en español (es-MX) e inglés (en-US)

Licencia MIT. Ver [LICENSE](LICENSE).
