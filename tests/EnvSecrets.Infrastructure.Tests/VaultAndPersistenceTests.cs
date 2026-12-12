using EnvSecrets.Application.Features;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EnvSecrets.Infrastructure.Tests;

public class VaultAndPersistenceTests
{
    [Fact]
    public async Task Vault_RejectsWrongPassword_AndSurvivesRestart()
    {
        var root = TempRoot();
        var database = Path.Combine(root, "vault.db");
        var provider = await Host(database);
        var vault = provider.GetRequiredService<VaultService>();
        var recovery = await vault.CreateAsync("correct-horse-battery", CancellationToken.None);
        await vault.LockAsync(CancellationToken.None);
        var wrong = await Assert.ThrowsAsync<Application.Exceptions.AppException>(() => vault.UnlockAsync("incorrect-horse", CancellationToken.None));
        Assert.Equal("Vault.Unlock.Failed", wrong.Code);
        await provider.DisposeAsync();

        var restarted = await Host(database);
        var session = restarted.GetRequiredService<Application.Abstractions.IVaultSession>();
        await session.UnlockWithRecoveryAsync(recovery, CancellationToken.None);
        Assert.True(session.IsUnlocked);
        await restarted.DisposeAsync();
    }

    [Fact]
    public async Task Secret_RoundTrip_IsNotPlaintext_AndDetectsTampering()
    {
        var root = TempRoot();
        var database = Path.Combine(root, "vault.db");
        var provider = await Host(database);
        var vault = provider.GetRequiredService<VaultService>();
        await vault.CreateAsync("correct-horse-battery", CancellationToken.None);
        var projects = provider.GetRequiredService<ProjectService>();
        var environments = provider.GetRequiredService<EnvironmentService>();
        var secrets = provider.GetRequiredService<SecretService>();
        var projectId = await projects.CreateAsync("SIGEST API", null, "folder", "blue", CancellationToken.None);
        var environmentId = (await environments.CreateAsync(projectId, EnvironmentTemplate.Basic, null, CancellationToken.None))[0];
        var secretId = await secrets.CreateAsync(environmentId, "DATABASE_CONNECTION_STRING", null, Domain.Enums.SecretType.ConnectionString, Domain.Enums.JsonValueType.String, true, "SYNTHETIC_VALUE", CancellationToken.None);
        await provider.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        await using (var checkpoint = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + database))
        {
            await checkpoint.OpenAsync();
            await using var command = checkpoint.CreateCommand();
            command.CommandText = "PRAGMA wal_checkpoint(FULL);";
            await command.ExecuteNonQueryAsync();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var stored = File.ReadAllText(database);
        Assert.DoesNotContain("SYNTHETIC_VALUE", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("correct-horse-battery", stored, StringComparison.Ordinal);

        var restarted = await Host(database);
        await restarted.GetRequiredService<VaultService>().UnlockAsync("correct-horse-battery", CancellationToken.None);
        var revealed = await restarted.GetRequiredService<SecretService>().RevealAsync(secretId, CancellationToken.None);
        Assert.Equal("SYNTHETIC_VALUE", revealed);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + database))
        {
            await connection.OpenAsync();
            await using var read = connection.CreateCommand();
            read.CommandText = "SELECT AuthenticationTag FROM Secrets WHERE Id = $id COLLATE NOCASE";
            read.Parameters.AddWithValue("$id", secretId.ToString());
            var tag = (byte[])(await read.ExecuteScalarAsync())!;
            tag[0] ^= 0xFF;
            await using var write = connection.CreateCommand();
            write.CommandText = "UPDATE Secrets SET AuthenticationTag = $tag WHERE Id = $id COLLATE NOCASE";
            write.Parameters.AddWithValue("$tag", tag);
            write.Parameters.AddWithValue("$id", secretId.ToString());
            Assert.Equal(1, await write.ExecuteNonQueryAsync());
        }

        var tampered = await Assert.ThrowsAsync<Application.Exceptions.AppException>(() => restarted.GetRequiredService<SecretService>().RevealAsync(secretId, CancellationToken.None));
        Assert.Equal("Secret.Cipher.AuthenticationFailed", tampered.Code);
        await restarted.DisposeAsync();
    }

    [Fact]
    public async Task TransactionRollback_AndBackup_DoNotLoseThePreviousCopy()
    {
        var root = TempRoot();
        var database = Path.Combine(root, "vault.db");
        var provider = await Host(database);
        var factory = provider.GetRequiredService<Application.Abstractions.IUnitOfWorkFactory>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
        {
            var work = factory.Create();
            return work.ExecuteAsync(async ct =>
            {
                await work.Projects.AddAsync(Project.Create("Temp", null, "folder", "blue"), ct);
                throw new InvalidOperationException("fail");
            }, CancellationToken.None);
        });
        await using (var check = factory.Create())
        {
            Assert.Empty(await check.Projects.ListAsync(CancellationToken.None));
        }

        var maintenance = provider.GetRequiredService<Application.Abstractions.IVaultMaintenance>();
        var first = await maintenance.CreateBackupAsync(CancellationToken.None);
        await Task.Delay(20);
        var second = await maintenance.CreateBackupAsync(CancellationToken.None);
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
        await provider.DisposeAsync();
    }

    private static string TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "envsecrets-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task<ServiceProvider> Host(string database)
    {
        var services = new ServiceCollection();
        services.AddEnvSecretsInfrastructure(database);
        services.AddSingleton<ProjectService>();
        services.AddSingleton<EnvironmentService>();
        services.AddSingleton<SecretService>();
        services.AddSingleton<VaultService>();
        var provider = services.BuildServiceProvider();
        await provider.InitializeDatabaseAsync(CancellationToken.None);
        return provider;
    }
}
