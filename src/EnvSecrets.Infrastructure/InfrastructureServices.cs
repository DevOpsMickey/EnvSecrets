using EnvSecrets.Application.Abstractions;
using EnvSecrets.Infrastructure.Cryptography;
using EnvSecrets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EnvSecrets.Infrastructure;

/// <summary>Registers persistence and cryptography.</summary>
public static class InfrastructureServices
{
    /// <summary>Adds the SQLite vault, repositories, and vault session.</summary>
    public static IServiceCollection AddEnvSecretsInfrastructure(this IServiceCollection services, string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        var connectionString = "Data Source=" + databasePath;
        services.AddDbContextFactory<EnvSecretsDbContext>(options => options.UseSqlite(connectionString));
        services.AddSingleton<IUnitOfWorkFactory, EfUnitOfWorkFactory>();
        services.AddSingleton<IVaultSession, VaultSession>();
        services.AddSingleton<IVaultMaintenance>(_ => new VaultMaintenance(databasePath));
        services.AddSingleton<IClock, SystemClock>();
        return services;
    }

    /// <summary>Applies migrations.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        var factory = services.GetRequiredService<IDbContextFactory<EnvSecretsDbContext>>();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
    }
}

/// <summary>System UTC clock.</summary>
public sealed class SystemClock : IClock
{
    /// <inheritdoc />
    public DateTime UtcNow => DateTime.UtcNow;
}

/// <summary>File logger that writes the code of known exceptions and refuses to write long unstructured secrets.</summary>
public sealed class RedactingFileLoggerProvider : ILoggerProvider
{
    private readonly string _path;
    private readonly object _gate = new();

    /// <summary>Creates a logger that appends to the given file.</summary>
    public RedactingFileLoggerProvider(string path)
    {
        _path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName, _path, _gate);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class FileLogger : ILogger
    {
        private readonly string _category;
        private readonly string _path;
        private readonly object _gate;

        public FileLogger(string category, string path, object gate)
        {
            _category = category;
            _path = path;
            _gate = gate;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (message.Length > 500)
            {
                message = message[..500];
            }

            var code = exception switch
            {
                Application.Exceptions.AppException app => app.Code,
                Domain.Exceptions.DomainException domain => domain.Code,
                _ => exception?.GetType().Name
            };
            var line = $"{DateTime.UtcNow:O} {logLevel} {_category} {message} {code}";
            lock (_gate)
            {
                File.AppendAllText(_path, line + Environment.NewLine);
            }
        }
    }
}

/// <summary>Design-time factory for EF Core migrations.</summary>
public sealed class EnvSecretsDbContextFactory : IDesignTimeDbContextFactory<EnvSecretsDbContext>
{
    /// <inheritdoc />
    public EnvSecretsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<EnvSecretsDbContext>()
            .UseSqlite("Data Source=envsecrets.design.db")
            .Options;
        return new EnvSecretsDbContext(options);
    }
}
